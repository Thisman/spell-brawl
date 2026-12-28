using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.WebSockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using Application = UnityEngine.Application;
using Debug = UnityEngine.Debug;

namespace SpellBrawl.Editor
{
    // Chromium receives real input over the DevTools protocol. The only game
    // state used by this test comes from public loopback diagnostics.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class WebTests
    {
        const string Output = "Logs/Smoke", Url = "http://127.0.0.1:4174/";
        const int Width = 1280, Height = 720;
        static Task running;

        [MenuItem("Spell Brawl/Tests/Check Web player")]
        public static void CheckPlayer() => StartCheck(false);

        [MenuItem("Spell Brawl/Tests/Check two tabs")]
        public static void CheckTwoTabs() => StartCheck(true);

        [MenuItem("Spell Brawl/Tests/Check Unity Relay")]
        public static void CheckRelay() => StartCheck(false,true);

        static void StartCheck(bool shared,bool relay=false)
        {
            if (running != null && !running.IsCompleted)
            {
                Debug.LogWarning("A Web player test is already running.");
                return;
            }
            // Exercise a separately unpacked archive, including a nested launch
            // path, without requiring the dedicated website or its cookie API.
            string page=relay ? Environment.GetEnvironmentVariable("SPELL_RELAY_TEST_URL") : null;
            bool enterCode=!string.IsNullOrEmpty(page);
            if (enterCode && (!Uri.TryCreate(page,UriKind.Absolute,out var address) || !address.IsLoopback ||
                address.Scheme!="http" || address.Query!="" || address.Fragment!="" || address.UserInfo!=""))
                throw new ArgumentException("Expected a loopback HTTP address without credentials, query or fragment.");
            string url=(enterCode ? page : Url)+(relay ? "?network=relay" : "");
            Debug.Log((shared ? "Checking two tabs in one profile at " : "Checking the Web player at ") + url);
            running = Task.Run(() => Run(shared,relay,url,enterCode));
            if (Application.isBatchMode) running.GetAwaiter().GetResult();
            else Observe(running);
        }

        static async void Observe(Task check)
        {
            try { await check; }
            catch (Exception e) { Debug.LogException(e); }
        }

        static string Chrome()
        {
            string path = Environment.GetEnvironmentVariable("SPELL_CHROME");
            if (!string.IsNullOrEmpty(path)) return path;
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string shells = Path.Combine(home, "Library", "Caches", "ms-playwright");
            var candidates = Directory.Exists(shells)
                ? Directory.EnumerateFiles(shells, "chrome-headless-shell", SearchOption.AllDirectories).OrderByDescending(x => x)
                : Enumerable.Empty<string>();
            return candidates.Concat(new[] {
                "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome",
                "/usr/bin/chromium", "/usr/bin/google-chrome",
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Google", "Chrome", "Application", "chrome.exe")
            }).FirstOrDefault(File.Exists) ?? throw new FileNotFoundException("Set SPELL_CHROME to a local Chromium executable.");
        }

        static async Task Run(bool shared,bool relay,string url,bool enterCode)
        {
            string executable = Chrome();
            Directory.CreateDirectory(Output);
            string profile = Path.Combine(Path.GetTempPath(), "spell-web-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(profile);
            var start = new ProcessStartInfo(executable) {
                UseShellExecute = false, RedirectStandardError = true, CreateNoWindow = true,
                Arguments = string.Join(" ",new[] {
                    "--headless", "--remote-debugging-port=0", "\"--user-data-dir=" + profile + "\"",
                    $"--window-size={Width},{Height}", "--force-device-scale-factor=1",
                    "--enable-unsafe-swiftshader", "--use-angle=swiftshader", "--no-first-run",
                    "--disable-backgrounding-occluded-windows", "--disable-renderer-backgrounding",
                    "--disable-background-timer-throttling", "--mute-audio", "about:blank"
                })
            };
            using var chrome = new Process { StartInfo = start };
            using var browser = new Tab("browser");
            bool started = false;
            try
            {
                started = chrome.Start();
                if (!started) throw new Exception("Could not start Chromium");
                chrome.BeginErrorReadLine();
                string portFile = Path.Combine(profile,"DevToolsActivePort");
                string[] endpoint = Array.Empty<string>();
                for (int i=0; i<200 && !chrome.HasExited; i++)
                {
                    if (File.Exists(portFile)) endpoint = File.ReadAllLines(portFile);
                    if (endpoint.Length>=2) break;
                    await Task.Delay(50);
                }
                if (endpoint.Length<2) throw new Exception("Chromium failed to start its debugger");
                await browser.Connect(new Uri("ws://127.0.0.1:" + endpoint[0] + endpoint[1]));
                string sharedContext = shared ? await browser.NewContext() : null;
                using var host = new Tab("host",sharedContext);
                using var guest = new Tab("guest",sharedContext);
                try
                {
                    await host.Open(browser,url);
                    if (!shared && !relay)
                    {
                        await host.Screenshot("menu");
                        if (Environment.GetEnvironmentVariable("SPELL_WEB_MENU_ONLY")=="1") return;
                        await CheckSolo(host);
                    }
                    await CheckMatch(browser,url,host,guest,shared,relay,enterCode);
                    Debug.Log("WebGL smoke passed. Screenshots in " + Output);
                }
                catch
                {
                    await host.FailureShot();
                    await guest.FailureShot();
                    throw;
                }
            }
            finally
            {
                if (started && !chrome.HasExited)
                {
                    await browser.CloseBrowser();
                    if (!chrome.WaitForExit(3000)) { chrome.Kill(); chrome.WaitForExit(3000); }
                }
                try { Directory.Delete(profile,true); }
                catch (IOException e) { Debug.LogWarning(e.Message); }
            }
        }

        sealed class Tab : IDisposable
        {
            readonly string label,sharedContext;
            readonly ClientWebSocket socket = new ClientWebSocket();
            bool requestedSeat;
            readonly HashSet<string> handshakes = new HashSet<string>();
            readonly byte[] chunk = new byte[65536];
            readonly List<string> errors = new List<string>();
            int serial,port;
            string reloading;
            bool wasm,data,ready,relay;

            public Tab(string label,string sharedContext=null)
            {
                this.label = label;
                this.sharedContext = sharedContext;
            }
            public int Metrics {get; private set;}
            public JObject State {get; private set;}
            public JToken Room => State["room"];
            public bool Phase(string name) => State!=null && (string)Room["phase"]==name;
            public bool SocketConnected => handshakes.Count>0;
            public int Received {get; private set;}
            public bool SoloPlay {get; private set;}
            public void Dispose() => socket.Dispose();

            public async Task Connect(Uri location)
            {
                port=location.Port;
                socket.Options.Proxy=null;
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
                await socket.ConnectAsync(location,timeout.Token);
            }

            public async Task CloseBrowser()
            {
                if (socket.State!=WebSocketState.Open) return;
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
                try { await Send("Browser.close",null,timeout.Token); }
                catch (WebSocketException) { }
                catch (OperationCanceledException) { }
            }

            public async Task<string> NewContext()
            {
                var context=await Call("Target.createBrowserContext");
                string id=(string)context["browserContextId"];
                Check(!string.IsNullOrEmpty(id),"Chromium did not create an isolated test profile");
                return id;
            }

            public async Task Open(Tab browser,string url)
            {
                relay=GameEntry.Parameter(url,"network")=="relay";
                string profile=sharedContext ?? await browser.NewContext();
                var target=await browser.Call("Target.createTarget",new {
                    url="about:blank",browserContextId=profile
                });
                await Connect(new Uri("ws://127.0.0.1:"+browser.port+"/devtools/page/"+target["targetId"]));
                await Call("Page.enable");
                await Call("Runtime.enable");
                await Call("Network.enable");
                await Call("Emulation.setDeviceMetricsOverride",new {width=Width,height=Height,deviceScaleFactor=1,mobile=false});
                // Unity detects touch capability when the Web player starts.
                if (sharedContext==null && label=="host")
                    await Call("Emulation.setTouchEmulationEnabled",new {enabled=true,maxTouchPoints=5});
                await Call("Emulation.setFocusEmulationEnabled",new {enabled=true});
                var location=new UriBuilder(url);
                location.Query=string.Join("&",new[]{location.Query.TrimStart('?'),"testing=1",
                    sharedContext==null ? "seat="+label : ""}.Where(x=>x.Length>0));
                await Call("Page.navigate",new {url=location.Uri.AbsoluteUri});
                await Wait("Unity WebGL assets",()=>wasm && data,60);
                await Wait("Unity startup",()=>ready,60);
                await Task.Delay(500);
            }

            public async Task ReloadAndResume(string phase)
            {
                string id=(string)State["id"],code=(string)Room["code"];
                int rev=(int)State["rev"],ack=(int)State["ack"];
                var tree=await Call("Page.getFrameTree");
                reloading=(string)tree["frameTree"]["frame"]["loaderId"];
                if (sharedContext!=null)
                {
                    // Stop the old player first. It writes PlayerPrefs on unload,
                    // which would otherwise repopulate the data we just cleared.
                    string address=(string)tree["frameTree"]["frame"]["url"];
                    await Call("Page.navigate",new {url="about:blank"});
                    await Wait("guest unloaded",()=>reloading==null,15);
                    var blank=await Call("Page.getFrameTree");
                    reloading=(string)blank["frameTree"]["frame"]["loaderId"];
                    await Call("Storage.clearDataForOrigin",new {
                        origin=new Uri(Url).GetLeftPart(UriPartial.Authority),
                        storageTypes="indexeddb,local_storage"
                    });
                    Debug.Log("Cleared test IndexedDB and local storage before "+phase+" reload");
                    await Call("Page.navigate",new {url=address});
                }
                else await Call("Page.reload");
                // Unity must recover the seat automatically, without clicking Join.
                await Wait("a new document",()=>reloading==null,30);
                await Wait("Unity after reload",()=>ready,60);
                await Wait("new Unity Transport WebSocket",()=>SocketConnected && Received>0,30);
                await Wait("automatic "+phase+" reconnect",()=>Phase(phase),30);
                Check((string)State["id"]==id && (string)Room["code"]==code,
                    "The reloaded player did not recover the same seat");
                if (sharedContext!=null)
                    Check(requestedSeat,"The guest never requested its backup after losing PlayerPrefs");
                int restoredAck=(int)State["ack"];
                Check((int)State["rev"]>rev && restoredAck>=ack &&
                    (phase=="play" ? restoredAck>0 : restoredAck==ack),
                    "Reconnection reset the authoritative revision or acknowledged inputs");
                Check(Room["players"].Count()==2 && Room["players"].Count(p=>(string)p["id"]==id)==1,
                    "Reconnection created duplicate seats");
                await Task.Delay(500);
                await Screenshot(label+"-resumed-"+phase);
                Debug.Log($"{label} resumed {phase} with the same seat, ack {ack} -> {restoredAck}, {Received} new WebSocket frames");
            }

            void UnityLog(string msg)
            {
                const string marker="SB_TEST ";
                int begin=msg.IndexOf(marker,StringComparison.Ordinal);
                if (begin<0) return;
                var line=msg.Substring(begin+marker.Length).Split('\n')[0].Trim();
                if (line=="ready") ready=true;
                else if (line=="solo-play") SoloPlay=true;
                else if (line.StartsWith("{",StringComparison.Ordinal))
                {
                    var reply=JObject.Parse(line);
                    if (State==null || (int)reply["rev"]>=(int)State["rev"]) State=reply;
                }
            }

            void Event(string method,JToken value)
            {
                if (relay && method=="Network.requestWillBeSent" &&
                    Uri.TryCreate((string)value["request"]?["url"],UriKind.Absolute,out var request) && request.IsLoopback &&
                    (request.AbsolutePath is "/api" or "/metrics" || request.AbsolutePath.StartsWith("/seat/",StringComparison.Ordinal)))
                    errors.Add("Relay tried to contact dedicated endpoint "+request.AbsolutePath);
                if (relay && method=="Network.webSocketCreated")
                {
                    var target=new Uri((string)value["url"]);
                    Check(target.Scheme=="wss" && !target.IsLoopback,"Expected secure Unity Relay WebSocket");
                    Debug.Log(label+" WSS "+target.Host);
                }
                if (method=="Page.frameNavigated" && reloading!=null)
                {
                    var frame=value["frame"];
                    if (frame["parentId"]==null && (string)frame["loaderId"]!=reloading)
                    {
                        // Only the new document may supply a reconnect snapshot.
                        reloading=null;
                        State=null;
                        ready=wasm=data=SoloPlay=false;
                        requestedSeat=false;
                        handshakes.Clear();
                        Received=0;
                    }
                }
                if (method=="Network.webSocketHandshakeResponseReceived" && (int)value["response"]["status"]==101)
                    handshakes.Add((string)value["requestId"]);
                if (method=="Network.webSocketFrameReceived" && handshakes.Contains((string)value["requestId"])) Received++;
                if (method=="Runtime.exceptionThrown")
                    errors.Add((string)value["exceptionDetails"]["text"] ?? "Uncaught exception");
                if (method=="Runtime.consoleAPICalled")
                {
                    foreach (var arg in value["args"])
                    {
                        if (arg["value"]?.Type!=JTokenType.String) continue;
                        string msg=(string)arg["value"];
                        UnityLog(msg);
                        if (relay && msg.StartsWith("Unity Relay: ",StringComparison.Ordinal))
                            errors.Add(msg.Split('\n')[0]);
                        if (Regex.IsMatch(msg,@"\b\w*Exception:|RuntimeError:|SuspendError:|WebGL context lost|Aborted\("))
                            errors.Add(msg.Substring(0,Math.Min(400,msg.Length)));
                    }
                }
                if (method=="Network.responseReceived")
                {
                    var response=value["response"];
                    string path=new Uri((string)response["url"]).AbsolutePath;
                    wasm |= path.Contains(".wasm");
                    data |= path.Contains(".data");
                    if (path=="/metrics") Metrics++;
                    // The save request cannot precede the WebSocket handshake.
                    // A successful seat response before it must be a restore.
                    if (path.StartsWith("/seat/",StringComparison.Ordinal) &&
                        !SocketConnected && (int)response["status"]==200) requestedSeat=true;
                    if ((path=="/metrics" || path.StartsWith("/seat/",StringComparison.Ordinal)) && (int)response["status"]>=400)
                        errors.Add("HTTP "+response["status"]+" at "+path);
                }
            }

            async Task<int> Send(string method,object args,CancellationToken cancel)
            {
                int id=++serial;
                byte[] bytes=Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(new {id,method,@params=args ?? new {}}));
                await socket.SendAsync(new ArraySegment<byte>(bytes),WebSocketMessageType.Text,true,cancel);
                return id;
            }

            async Task<JToken> Call(string method,object args=null,bool check=true)
            {
                using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(35));
                int id=await Send(method,args,timeout.Token);
                while (true)
                {
                    using var buffer = new MemoryStream();
                    WebSocketReceiveResult result;
                    do
                    {
                        result=await socket.ReceiveAsync(new ArraySegment<byte>(chunk),timeout.Token);
                        if (result.MessageType==WebSocketMessageType.Close) throw new Exception("Chromium tab closed");
                        buffer.Write(chunk,0,result.Count);
                    } while (!result.EndOfMessage);
                    var message=JObject.Parse(Encoding.UTF8.GetString(buffer.GetBuffer(),0,(int)buffer.Length));
                    if ((string)message["method"]=="Page.javascriptDialogOpening")
                    {
                        // WebGL reports fatal player errors in a blocking alert.
                        // Dismiss it so the diagnostic frame can still be saved.
                        errors.Add((string)message["params"]["message"]);
                        await Send("Page.handleJavaScriptDialog",new {accept=true},timeout.Token);
                        continue;
                    }
                    if (message["method"]!=null)
                    {
                        Event((string)message["method"],message["params"]);
                        continue;
                    }
                    if ((int)message["id"]!=id) continue;
                    if (message["error"]!=null) throw new Exception(method+" failed: "+message["error"]);
                    if (check && errors.Count>0) throw new Exception(label+" reported "+errors[0]);
                    return message["result"];
                }
            }

            public async Task Wait(string stage,Func<bool> condition,int seconds=15)
            {
                var elapsed=Stopwatch.StartNew();
                while (!condition())
                {
                    if (elapsed.Elapsed.TotalSeconds>seconds)
                        throw new TimeoutException(label+" timed out waiting for "+stage+".");
                    await Task.Delay(100);
                    await Call("Page.getFrameTree");
                }
            }

            public async Task Screenshot(string name,bool check=true)
            {
                // A room phase may already have changed while Unity still displays Loading.
                byte[] png;
                for (int attempt=0;;attempt++)
                {
                    var result=await Call("Page.captureScreenshot",new {format="png",fromSurface=true,
                        clip=new {x=0,y=0,width=Width,height=Height,scale=1}},check);
                    png=Convert.FromBase64String((string)result["data"]);
                    if (!check || png.Length>=20_000 || attempt==8) break;
                    await Task.Delay(200);
                }
                string file=Path.Combine(Output,(sharedContext==null ? "" : "two-tabs-")+name+".png");
                await File.WriteAllBytesAsync(file,png);
                Debug.Log(file);
                if (check && png.Length<20_000) throw new Exception("Unexpected blank frame at "+name);
            }
            public async Task Click(int x,int y,int pause=185,int dragX=0)
            {
                await Call("Input.dispatchMouseEvent",new {type="mouseMoved",x,y});
                await Call("Input.dispatchMouseEvent",new {type="mousePressed",x,y,button="left",buttons=1,clickCount=1});
                await Task.Delay(95);
                if (dragX!=0)
                {
                    x+=dragX;
                    await Call("Input.dispatchMouseEvent",new {type="mouseMoved",x,y,button="left",buttons=1});
                    await Task.Delay(140);
                }
                await Call("Input.dispatchMouseEvent",new {type="mouseReleased",x,y,button="left",buttons=0,clickCount=1});
                await Call("Input.dispatchMouseEvent",new {type="mouseMoved",x=612,y=180});
                await Task.Delay(pause);
            }

            public async Task CheckLegacySceneLink(string scene)
            {
                ready=wasm=data=false;
                await Call("Page.navigate",new { url=Url+"?scene="+scene+"&testing=1&seat="+label });
                await Wait("main menu for old scene link "+scene,()=>ready && wasm && data,60);
                await Task.Delay(750);
            }

            public async Task Tap(int x,int y)
            {
                await Call("Input.dispatchTouchEvent",new {type="touchStart",touchPoints=new[] {new {x,y,id=1}}});
                await Task.Delay(175);
                await Call("Input.dispatchTouchEvent",new {type="touchEnd",touchPoints=Array.Empty<object>()});
                await Task.Delay(450);
            }

            public async Task TypeLetter(char character='x')
            {
                string key=char.ToLowerInvariant(character).ToString();
                int windowsVirtualKeyCode=char.ToUpperInvariant(character);
                string code=(char.IsDigit(character) ? "Digit" : "Key")+char.ToUpperInvariant(character);
                await Call("Input.dispatchKeyEvent",new {type="keyDown",key,code,text=key,windowsVirtualKeyCode});
                await Task.Delay(160);
                await Call("Input.dispatchKeyEvent",new {type="keyUp",key,code,windowsVirtualKeyCode});
            }

            public async Task Key(string key,string code,int virtualKey,int hold=140)
            {
                foreach (string type in new[]{"rawKeyDown","keyUp"})
                {
                    await Call("Input.dispatchKeyEvent",new {type,key,code,windowsVirtualKeyCode=virtualKey});
                    await Task.Delay(hold);
                }
            }
            // A resize can span several WebGL frames. Verify the canvas first,
            // then compare the label only after UI Toolkit has repainted it.
            public async Task<string> RenderScale()
            {
                var document=await Call("DOM.getDocument",new {depth=0});
                var canvas=await Call("DOM.querySelector",new {nodeId=(int)document["root"]["nodeId"],selector="canvas"});
                int nodeId=(int)canvas["nodeId"];
                const int width=Width, height=Height;
                var elapsed=Stopwatch.StartNew();
                string previous=null;
                while (elapsed.Elapsed.TotalSeconds<8)
                {
                    var response=await Call("DOM.getAttributes",new {nodeId});
                    var values=(JArray)response["attributes"];
                    string Attribute(string name)
                    {
                        for (int i=0;i<values.Count;i+=2)
                            if ((string)values[i]==name) return (string)values[i+1];
                        return null;
                    }
                    if (Attribute("height")==height.ToString() && Attribute("width")==width.ToString())
                    {
                        // Stay inside the pixel frame at fractional canvas scales.
                        var label=await Region(814,323,222,30);
                        if (previous==label) return label;
                        previous=label;
                    }
                    else previous=null;
                    await Task.Delay(150);
                }
                throw new TimeoutException($"Expected a {width} × {height} canvas and a stable resolution label");
            }

            public async Task<string> Region(int x,int y,int width,int height)
            {
                var result=await Call("Page.captureScreenshot",new {format="png",clip=new {x,y,width,height,scale=1}});
                return (string)result["data"];
            }
            public async Task FailureShot()
            {
                if (socket.State==WebSocketState.Open)
                    try { await Screenshot(label+"-failure",false); } catch { }
            }
        }

        static void Check(bool success,string description)
        {
            if (!success) throw new Exception(description);
        }

        static async Task CheckSettings(Tab host)
        {
            // Full-screen settings. Sample the heading outside the tabs,
            // then compare each edited control across the full track.
            Task<string> Header() => host.Region(179,59,228,38);
            string home = await Header();
            await host.Click(1158,52,400);
            string title = await Header();
            Check(home!=title,"The settings button did not open its panel");
            async Task Change(int x,int y,string control)
            {
                string before = await host.Region(179,y-13,922,26);
                await host.Click(x,y,300);
                Check(title==await Header(),control+" dismissed settings");
                Check(before!=await host.Region(179,y-13,922,26),control+" did not change");
            }
            await host.Click(507,266);
            Check(title==await Header(),"Clicking a sound label dismissed settings");
            await Change(754,304,"Master volume");
            await Change(640,377,"Interface volume");
            await Change(526,450,"Battle volume");
            await Change(203,502,"Mute");
            await host.Screenshot("settings-sound");
            await Change(203,502,"Unmute");
            // UI Toolkit preserves keyboard focus on the last button.
            // Compare only the restored values, excluding focused arrows.
            Task<string> Levels() => host.Region(179,255,922,216);
            string sound = await Levels();

            await host.Click(640,156);
            Check(sound!=await Levels(),"Graphics tab did not open");
            string graphics = await host.RenderScale();
            await host.Screenshot("settings-graphics");
            // Scaling the world must keep the web canvas and UI at native size.
            await host.Click(775,338,700);
            string reduced = await host.RenderScale();
            Check(graphics!=reduced,"Render scale label did not change");
            await host.Click(1077,338,700);
            Check(graphics==await host.RenderScale(),"Render scale did not return to native");
            await Change(775,402,"Anti-aliasing");
            await host.Click(1077,402,300);

            await host.Click(954,156);
            await Change(738,242,"Camera sensitivity");
            await Change(575,326,"Scroll speed");
            await Change(203,388,"Invert Y");
            await host.Screenshot("settings-controls");
            await host.Key("Escape","Escape",27);
            Check(title!=await Header(),"Escape did not close settings");
            await host.Key("Escape","Escape",27);
            Check(title!=await Header(),"Escape opened settings on the main menu");
            await host.Click(1158,52,400);
            Check(title==await Header(),"The gear did not reopen settings");
            Check(sound==await Levels(),"Master volume changed when reopening settings");
            await host.Click(954,642);
            Check(title!=await Header(),"Done did not close settings");
        }

        static async Task CheckSolo(Tab host)
        {
            // Mouse and touch share the layout. Start on an empty part
            // of the scene to exercise switching the active input device.
            await host.Click(625,170,400);
            await host.Click(410,355);
            await host.TypeLetter();
            await host.Click(584,190,360);
            await host.Screenshot("typed");
            await host.Click(307,607,750);
            await host.Click(302,112); // Morrow
            await host.Tap(362,112); // Pebble
            await host.Screenshot("model");
            var front=await host.Region(740,100,390,430);
            await host.Click(808,360,450,dragX:262);
            await host.Screenshot("model-rotated");
            Check(front!=await host.Region(740,100,390,430),"Model did not rotate");
            await host.Click(62,52,700);
            await host.Screenshot("saved");
            await CheckSettings(host);
            await host.Click(307,544,400);
            await host.Screenshot("join");
            await host.Key("Escape","Escape",27);
            await host.CheckLegacySceneLink("spells");
            await host.CheckLegacySceneLink("models");
            await host.Click(307,418,400);
            await host.Screenshot("solo-draft");
            for (int i=0;i<7;i++) await host.Click(650,377,245);
            await host.Screenshot("countdown");
            await host.Wait("solo play",()=>host.SoloPlay);
            await host.Key("w","KeyW",87);
            await host.Key(" ","Space",32);
            await host.Click(566,652);
            await host.Screenshot("solo-play");
            await host.Key("Escape","Escape",27);
            await host.Screenshot("solo-pause");
            await host.Click(640,458);
            await host.Screenshot("solo-leave");
            await host.Click(776,426,750);
            await host.Screenshot("returned");
            await host.Wait("draft, round start and exit reports",()=>host.Metrics>=9);
        }

        static async Task CheckMatch(Tab browser,string url,Tab host,Tab guest,bool shared,bool relay,bool enterCode)
        {
            await host.Click(307,481,750);
            await host.Wait("create",()=>host.Phase("lobby"),relay ? 55 : 15);
            if (!shared && !relay)
            {
                var saved=host.Room["players"][0];
                Check(((string)saved["name"]).EndsWith("x",StringComparison.OrdinalIgnoreCase),"The name field did not receive keyboard input");
                int selected=OutfitCode.ForCharacter(6);
                Check((int)saved["skin"]==OutfitCode.Palette(selected),"The character palette did not reach the lobby. Skin was "+saved["skin"]);
                Check((int)saved["outfit"]==selected,"The touch-selected character did not reach the lobby. Outfit was "+saved["outfit"]);
            }
            string code=(string)host.Room["code"];
            // The first lobby snapshot precedes the additive scene's layout.
            await Task.Delay(350);
            await host.Click(138,relay ? 525 : 501);
            await host.Wait("disable bot fill",()=>!(bool)host.Room["fill"]);
            string invitation=url+(relay ? "&" : "?")+"room="+code;
            Check(RoomClient.InviteCode(invitation)==code,"The generated room code is invalid");
            await guest.Open(browser,enterCode ? url : invitation);
            if (enterCode)
            {
                await guest.Click(307,544,400);
                foreach (char c in code) await guest.TypeLetter(c);
                await guest.Screenshot("typed-code");
                await guest.Click(640,457);
            }
            await guest.Wait("join",()=>guest.Phase("lobby"),relay ? 55 : 15);
            Check((string)guest.Room["code"]==code && (string)guest.State["id"]!=
                (string)host.State["id"],"Invitation did not join as a separate player");
            await host.Wait("two players",()=>host.Room["players"].Count()==2);
            await host.Screenshot("lobby");
            await guest.ReloadAndResume("lobby");
            await host.Click(1036,relay ? 589 : 613);
            async Task Battle(Tab tab,string name)
            {
                await tab.Wait("draft",()=>tab.Phase("draft"));
                await Task.Delay(350);
                await tab.Screenshot(name+"-draft");
                for (int i=0;i<7;i++)
                {
                    await tab.Click(650,377,260);
                    await tab.Wait("card "+(i+1),()=>(int)tab.Room["step"]>i);
                }
                await tab.Wait("play",()=>tab.Phase("play"));
                await Task.Delay(350);
                await tab.Key("w","KeyW",87);
                await tab.Key(" ","Space",32);
                // Chromium refuses pointer lock in the background host tab.
                if (tab == host) await tab.Key("v","KeyV",86);
                await tab.Click(567,649);
                await tab.Wait("authoritative action acknowledgment",()=>(int)tab.State["ack"]>0);
                await tab.Screenshot(name+"-play");
                Check(tab.Room["players"].Count()==2,"Unexpected bots in duel");
            }
            await Task.WhenAll(Battle(host,"host"),Battle(guest,"guest"));
            foreach (var tab in new[] {host,guest})
            {
                Debug.Log($"Unity Transport WebSocket, handshake {tab.SocketConnected}, {tab.Received} frames received");
                Check(tab.SocketConnected && tab.Received>10,"Room did not use Unity Transport");
            }
            await guest.ReloadAndResume("play");
            Check(guest.Room["picks"].Count()==7,"Reconnection lost the drafted cards");
        }
    }
}

