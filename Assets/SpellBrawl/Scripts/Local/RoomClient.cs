using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using static System.Math;

namespace SpellBrawl
{
#if UNITY_6000_7_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    public sealed partial class RoomClient : IDisposable
    {
        const string Pref="spellbrawl.api", Token="spellbrawl.token", DirectPref="spellbrawl.direct";
        internal const string DefaultEndpoint="http://127.0.0.1:4174/api";
#if UNITY_EDITOR
        // A separate Play + Server launch must not overwrite the user's F8 setting.
        internal static string PlayEndpoint
        {
            get => UnityEditor.SessionState.GetString("SpellBrawl.PlayEndpoint","");
            set => UnityEditor.SessionState.SetString("SpellBrawl.PlayEndpoint",value);
        }
#endif

        public static string Endpoint
        {
            get
            {
#if UNITY_EDITOR
                if (PlayEndpoint.Length!=0) return PlayEndpoint;
#endif
                if (Application.platform==RuntimePlatform.WebGLPlayer)
                    return new Uri(new Uri(Application.absoluteURL),"/api").AbsoluteUri;
                if (RoomNetworkSettings.Native)
                {
                    if (RelayPlay.Enabled) return "relay://unity";
                    return PlayerPrefs.GetString(Pref,RoomNetworkSettings.Current?.Endpoint ?? "");
                }
                return PlayerPrefs.GetString(Pref,DefaultEndpoint);
            }
            set
            {
                if (Application.platform==RuntimePlatform.WebGLPlayer) return;
                string url=string.IsNullOrWhiteSpace(value) ? DefaultEndpoint : value.Trim().TrimEnd('/');
                if (Uri.TryCreate(url,UriKind.Absolute,out var uri) && uri.AbsolutePath=="/")
                    url=uri.GetLeftPart(UriPartial.Authority)+"/api";
#if UNITY_EDITOR
                if (PlayEndpoint.Length!=0) { PlayEndpoint=url; return; }
#endif
                PlayerPrefs.SetString(Pref,url);
            }
        }

        public static string InviteCode(string url)
        {
            if (!Uri.TryCreate(url,UriKind.Absolute,out var location)) return "";
            foreach (var parameter in location.Query.TrimStart('?').Split('&'))
            {
                if (!parameter.StartsWith("room=",StringComparison.Ordinal)) continue;
                string code=Uri.UnescapeDataString(parameter.Substring(5)).Trim().ToUpperInvariant();
                if (RelayPlay.ForPage(url)) return RelayPlay.IsCode(code) ? code : "";
                if (code.Length!=5) return "";
                foreach (char c in code) if ("ABCDEFGHJKLMNPQRSTUVWXYZ23456789".IndexOf(c)<0) return "";
                return code;
            }
            return "";
        }

        static string RelayPage => RoomNetworkSettings.Native
            ? RoomNetworkSettings.Current?.InvitePage : Application.absoluteURL;
        public static bool CanCopyInviteLink => !RelayPlay.Enabled || !string.IsNullOrEmpty(RelayPage);

        public static string InviteUrl(string code)
        {
            if (!CanCopyInviteLink) return code;
            var link=RelayPlay.Enabled ? RelayPlay.Invite(RelayPage,code) :
                new Uri(Endpoint).GetLeftPart(UriPartial.Authority)+"/?room="+Uri.EscapeDataString(code);
            return link+(PlayerPrefs.GetString("spellbrawl.language")=="en" ? "&lang=en" : "");
        }

        [Serializable] sealed class Session
        {
            public string url,code,key;
            public long cursor;
            public int seq;
        }
        static Session saved;
        public static bool CanResume
        {
            get
            {
                if (saved==null)
                {
                    var value=BrowserSession.Get(Token);
                    if (!string.IsNullOrEmpty(value))
                        try { saved=JsonUtility.FromJson<Session>(value); } catch (ArgumentException) { }
                }
                return saved!=null && saved.url==Endpoint && saved.key?.Length==64 &&
                    (RelayPlay.Enabled ? RelayPlay.IsCode(saved.code) : saved.code?.Length==5);
            }
        }
        public static string ResumeCode => CanResume ? saved.code : "";

        [Serializable] sealed class Packet
        {
            public string t,key,code,op,name,id;
            public int protocol=2,step,skin,outfit,since;
            public bool fill=true,direct,relay,priority;
            public long cursor,n;
            public MovementPacket move;
            public MatchInput[] actions;
        }

        [Serializable] sealed class EventRow { public int rev=0; public BattleEvent[] events=null; }
        [Serializable] sealed class Relay { public string id=null; public ControlFrame frame=null; }
        [Serializable] sealed class Snapshot { public string id; public int rev,ack; public SoloRoom room; }
        [Serializable] sealed class Reply
        {
            public string id=null,error=null,messageKey=null,sim=null;
            public int ack=0,rev=0,round=0;
            public long cursor=0;
            public double age=0,roundTime=0;
            public bool retry=false,expired=false,left=false;
            public SoloRoom room=null;
            public MatchState frame=null;
            public EventRow[] eventRows=null;
            public Acknowledgment[] acks=null;
            public Relay[] relay=null;
        }

        public interface IRequest : IDisposable
        {
            bool Done { get; }
            string Response { get; }
        }

        sealed class Request : IRequest
        {
            readonly UnityWebRequest web;
            public Request(string url,string body)
            {
                web = new UnityWebRequest(url,"POST")
                {
                    timeout = 6, redirectLimit = 0,
                    uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body)),
                    downloadHandler = new DownloadHandlerBuffer()
                };
                web.SetRequestHeader("Content-Type","application/json");
                try { web.SendWebRequest(); }
                catch { web.Dispose(); throw; }
            }
            public bool Done => web.isDone;
            public string Response => web.result == UnityWebRequest.Result.Success ? web.downloadHandler.text : null;
            public void Dispose()
            {
                if (!web.isDone) web.Abort();
                web.Dispose();
            }
        }

        sealed class Flight
        {
            public Packet packet;
            public IRequest request;
            public double start;
            public bool live;
        }

        readonly Func<string,string,IRequest> send;
        readonly ushort localPort;
        readonly List<MatchInput> actions=new List<MatchInput>(10);
        readonly List<BattleEvent> feedback=new List<BattleEvent>();
        readonly List<Flight> flights=new List<Flight>(4);
        readonly MovementPacket move=new MovementPacket();
        Session seat;
        Packet command;
        Prediction prediction;
        PeerNetwork peers;
        UnityRoomTransport transport;
        bool fallback,loggedAction;
        long lastSuccess,n;
        double now,next,deadline,lastBolt=double.NegativeInfinity,lastDirect=double.NegativeInfinity;
        double lastPriority=double.NegativeInfinity,lastSend=double.NegativeInfinity,lastUpdate,backoff,rtt=.21;
        double frameDelta;
        bool frameOpen;
        int since,failures,round;
        bool urgent,priority;
        public SoloRoom Room { get; private set; } = new SoloRoom
        {
            phase="connecting",code="",host="",quick=false,
            players=Array.Empty<Seat>(),choices=Array.Empty<string>()
        };
        public string Id { get; private set; }
        public bool IsHost => Id!=null && Id==Room.host;
        public bool Reconnecting => failures>0;
        public bool Busy => command!=null;
        public bool Predicting => prediction!=null;
        public bool CanDirect => !relay && !fallback;
        public bool UsingTransport => transport?.Connected==true || relayHost?.Bound==true;
        public bool Direct { get; private set; }
        public int PeerCount => peers?.Count ?? 0;
        public int PeerTotal { get; private set; }
        public int PeerPing => PeerCount>0 ? ServerPing : 0;
        public int ServerPing { get; private set; }
        public int Rtt => PeerPing>0 ? PeerPing : ServerPing;
        public event Action<SoloRoom> RoomChanged;
        public event Action<MatchState> Frame, Confirmed;
        public event Action<string,string> Error;
        public event Action Left;

        public RoomClient(Func<string,string,IRequest> send=null)
        {
            relay=send==null && RelayPlay.Enabled;
            this.send=send ?? Send;
            Direct=CanDirect && PlayerPrefs.GetString(DirectPref)!="off";
        }

        // A local host may run multiple clients in one process. Its seats are
        // transient, independent of the player's saved server and resume token.
        public RoomClient(ushort localPort)
        {
            if (localPort==0) throw new ArgumentOutOfRangeException(nameof(localPort));
            this.localPort=localPort;
            send=Send;
            Direct=true;
        }

        IRequest Send(string url,string body)
        {
            if (relay) return arena!=null ? new HostReply(arena.Exchange(body)) : transport.Send(body,now);
            if (localPort!=0)
            {
                if (fallback) throw new InvalidOperationException("Local transport disconnected.");
                transport ??=new UnityRoomTransport("127.0.0.1",localPort);
                return transport.Send(body,now);
            }
            if (!fallback && transport==null)
            {
                var endpoint=new Uri(url);
                bool secure=endpoint.Scheme=="https";
                ushort port=secure ? (ushort)endpoint.Port : (ushort)7777;
                try { transport=new UnityRoomTransport(endpoint.Host,port,secure); }
                catch (Exception e) when (e is ArgumentException || e is InvalidOperationException)
                { fallback=true; }
            }
            if (transport!=null) return transport.Send(body,now);
            return new Request(url,body);
        }

        public double Remaining(double at) => Max(0,deadline-at);
        public void Create(string name,int skin,int outfit) => Open("create","",name,skin,outfit);
        public void Join(string code,string name,int skin,int outfit) => Open("join",code.Trim().ToUpperInvariant(),name,skin,outfit);

        static long Timestamp => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()*1000;
        void Open(string action,string code,string name,int skin,int outfit)
        {
            if (seat!=null) return;
            seat=new Session { url=localPort==0 ? Endpoint : DefaultEndpoint,code=code,key=BrowserSession.Secret(),cursor=Timestamp };
            n=seat.cursor;
            Queue(new Packet {t=action,name=name.Trim(),skin=skin,outfit=outfit,direct=Direct});
            if (relay) ConnectRelay(action=="create");
        }

        internal static bool RestoreSeat(string code,string key)
        {
            if (CanResume || key?.Length!=64 || code?.Length!=5) return false;
            foreach (char digit in key) if ("0123456789abcdef".IndexOf(digit)<0) return false;
            if (InviteCode("https://localhost/?room="+code)!=code) return false;
            saved=new Session { url=Endpoint, code=code, key=key };
            return true;
        }

        public void Resume()
        {
            if (localPort!=0 || seat!=null || !CanResume) return;
            seat=saved;
            n=seat.cursor=Max(seat.cursor,Timestamp);
            Queue(new Packet {t="resume"});
            if (relay) ConnectRelay(false);
        }
        public void Settings(bool fill) => Queue(new Packet {t="settings",fill=fill});
        public void Start() => Queue(new Packet {t="start"});
        public void Lobby() => Queue(new Packet {t="lobby"});
        public void Pick(int step,string id,double now) => Queue(new Packet {t="pick",step=step,id=id});
        public void SetDirect(bool on)
        {
            if (!CanDirect || Busy) return;
            Direct=on;
            if (localPort==0)
            {
                PlayerPrefs.SetString(DirectPref,on ? "on" : "off");
                PlayerPrefs.Save();
            }
            if (!on) DropPeers();
            Queue(new Packet {t="direct",direct=on});
        }

        public void Leave()
        {
            if (Id==null) { Close(); return; }
            if (command?.t=="leave") return;
            ClearInput();
            DropPeers();
            failures=0;
            command=null;
            Queue(new Packet {t="leave"});
        }

        void Queue(Packet value)
        {
            if (seat==null || Busy) return;
            value.op=Guid.NewGuid().ToString("N");
            command=value;
            next=backoff=0;
        }

        public void Input(MatchInput m)
        {
            if (seat==null || Room.phase!="play" || command?.t=="leave") return;
            bool changed=Maps.Hypot(m.x-move.x,m.z-move.z)>.22;
            move.x=m.x; move.z=m.z; move.ax=m.ax; move.az=m.az; move.d=m.d;
            MatchInput action=null;
            if (m.jump || m.cast>0 || m.cast==0 && now-lastBolt>=.065)
            {
                if (m.cast==0) lastBolt=now;
                // The input object is reused. Keep every cast's original aim through retries.
                action=new MatchInput {seq=++seat.seq,x=m.x,z=m.z,ax=m.ax,az=m.az,d=m.d,cast=m.cast,jump=m.jump};
                if (actions.Count==10) actions.RemoveAt(0);
                actions.Add(action);
            }
            n++;
            if (peers!=null && (changed || action!=null || now-lastDirect>=.024))
            {
                lastDirect=now;
                peers.Broadcast(ControlFrame.Create(n,round,m,actions));
            }
            prediction?.Input(m,action,now);
            if (changed || action!=null) urgent=true;
        }

        public void Update(double now)
        {
            BeginFrame(now);
            EndFrame();
        }

        // The game samples controls between these calls. Tests and clients
        // without a separate input pass can continue calling Update.
        public void BeginFrame(double now)
        {
            frameOpen=false;
            frameDelta=Min(.15,Max(0,now-lastUpdate));
            this.now=lastUpdate=now;
            if (seat==null) return;
            if (relay && !UpdateRelay()) return;
            peers?.Update(now);
            transport?.Receive(now);
            if (transport?.Failed==true)
            {
                if (relay) { ReconnectRelay(); return; }
                DropPeers();
                transport=null;
                fallback=true;
            }
            for (int i=0;i<flights.Count && seat!=null;)
            {
                var f=flights[i];
                if (!f.request.Done) { i++; continue; }
                flights.RemoveAt(i);
                string json=f.request.Response;
                f.request.Dispose();
                Reply reply=null;
                if (!string.IsNullOrEmpty(json))
                    try { reply=JsonUtility.FromJson<Reply>(json); } catch (ArgumentException) { }
                if (reply==null || reply.retry) Retry(f);
                else Receive(f,reply);
            }
            frameOpen=seat!=null;
        }

        // LateUpdate can safely close a frame skipped by the world renderer
        // (lobby, first snapshot, overlay, leaving or reconnection).
        public void EndFrame()
        {
            if (!frameOpen) return;
            frameOpen=false;
            PredictAndSend();
            transport?.Flush();
            arena?.Tick();
        }

        void PredictAndSend()
        {
            if (prediction!=null && command?.t!="leave")
            {
                var display=prediction.Render(now,frameDelta);
                if (display!=null)
                {
                    foreach (var e in display.events)
                    {
                        if (e.kind=="contact")
                        {
                            e.kind="hit";
                            if ((e.owner==Id || e.target==Id) && now-lastPriority>=.11)
                            { priority=urgent=true; lastPriority=now; }
                        }
                        feedback.Add(e);
                    }
                    display.events=feedback.ToArray();
                    feedback.Clear();
                    Present(display);
                }
            }
            if (seat==null || now<backoff) return;
            bool live=!Busy && Room.phase=="play";
            if (live && Predicting)
            {
                if (flights.Count>=(urgent ? 4 : 3)) return;
                double spacing=urgent ? .014 : Max(.05,Min(.14,rtt/2.7));
                if (now+.001<lastSend+spacing) return;
            }
            else if (flights.Count>0 || now<next && !urgent && !Busy) return;
            Transmit(live);
        }

        void Transmit(bool live)
        {
            if (!relay && (!Uri.TryCreate(seat.url,UriKind.Absolute,out var uri) ||
                !(uri.Scheme=="https" || uri.Scheme=="http" && (uri.IsLoopback || Application.platform==RuntimePlatform.WebGLPlayer))))
            {
                Close("error.unavailable","Для подключения нужен адрес HTTPS или локальный сервер.");
                return;
            }
            lastSend=now;
            var packet=command ?? new Packet {t="sync"};
            packet.key=seat.key; packet.code=seat.code; packet.cursor=++seat.cursor; packet.since=since;
            packet.n=n; packet.relay=live && PeerTotal>PeerCount; packet.priority=priority;
            packet.move=live && Predicting ? prediction.Packet(packet.cursor,now) : move;
            packet.actions=actions.ToArray();
            priority=urgent=false;
            var f=new Flight {packet=packet,start=now,live=live};
            try
            {
                f.request=send(seat.url,JsonUtility.ToJson(packet));
                flights.Add(f);
            }
            catch (Exception e) when (e is ArgumentException || e is InvalidOperationException) { Retry(f); }
        }

        void ClearInput()
        {
            actions.Clear();
            feedback.Clear();
            move.x=move.z=move.ax=move.az=move.d=0;
            lastBolt=double.NegativeInfinity;
            priority=urgent=false;
        }

        void Retry(Flight f)
        {
            if (f.packet.cursor<=lastSuccess) return;
            move.x=move.z=0;
            ++failures;
            if (failures>=3 && command?.t=="leave") Close();
            else if (failures>=3 && (Id==null || failures>=45))
                Close("error.unavailable","Сервер недоступен. Попробуйте ещё раз.",false);
            else backoff=now+Min(2.8,(f.live ? .115 : .35)*failures);
        }

        void Receive(Flight f,Reply reply)
        {
            if (reply.left) { Close(); return; }
            if (!string.IsNullOrEmpty(reply.error))
            {
                if (f.live && f.packet.cursor<lastSuccess) return;
                if (reply.expired || Id==null || f.packet.t=="leave") Close(reply.messageKey,reply.error);
                else
                {
                    if (command==f.packet) command=null;
                    Error?.Invoke(reply.messageKey,reply.error);
                    next=0;
                }
                return;
            }
            if (string.IsNullOrEmpty(reply.id) || reply.room?.players==null || reply.rev<1)
            { Retry(f); return; }
            lastSuccess=Max(lastSuccess,f.packet.cursor);
            failures=0; backoff=0;
            if (command==f.packet) command=null;
            ServerPing=(int)Round((now-f.start)*1000);
            if (f.live) rtt=.8*rtt+.2*(now-f.start);
            if (reply.rev<since) return;
            if (!string.IsNullOrEmpty(reply.room.mode) && reply.room.mode!="ffa")
            {
                Close("error.mode","Режим комнаты не поддерживается");
                return;
            }
            bool initial=Id==null;
            bool advanced=initial || reply.rev>since;
            bool phaseChanged=Room.phase!=reply.room.phase;
            seat.seq=Max(seat.seq,reply.ack);
            actions.RemoveAll(a=>a.seq<=reply.ack);
            if (phaseChanged)
            {
                CancelFlights();
                ClearInput();
                prediction=null;
            }
            Id=reply.id;
            if (initial)
            {
                seat.code=reply.room.code;
                if (localPort==0 && relayHost==null)
                {
                    saved=seat;
                    BrowserSession.Set(Token,JsonUtility.ToJson(seat));
                    BrowserSession.SaveSeat(seat.code,seat.key);
                }
            }
            // Older hosts may still send the original equipment and colour fields.
            foreach (var p in reply.room.players) (p.outfit,p.skin)=OutfitCode.Resolve(p.outfit);
            bool changed=initial || !SameRoom(Room,reply.room);
            Room=reply.room;
            round=reply.round;
            if (GameEntry.Testing && (changed || !loggedAction && reply.ack>0))
            {
                Debug.Log("SB_TEST "+JsonUtility.ToJson(new Snapshot {id=Id,rev=reply.rev,room=Room,ack=reply.ack}));
                if (reply.ack>0) loggedAction=true;
            }
            deadline=now+Room.left;
            double period=Room.phase switch
            {
                "play"=>.05, "lobby"=>.815, "draft"=>.62, "countdown"=>.158, _=>1.25
            };
            next=Busy ? 0 : f.start+period;
            if (command?.t=="leave") return;
            int previous=since;
            since=Max(since,reply.rev);
            if (changed)
            {
                SyncPeers();
                RoomChanged?.Invoke(Room);
            }
            if (seat==null) return;
            if (advanced && Room.phase is "play" or "results" or "countdown")
            {
                MatchState frame=reply.frame;
                if (frame?.players!=null)
                    foreach (var p in frame.players) (p.outfit,p.skin)=OutfitCode.Resolve(p.outfit);
                if (Room.phase=="play" && !string.IsNullOrEmpty(reply.sim))
                {
                    prediction ??=new Prediction(Id,now);
                    try { frame=prediction.Accept(reply.sim,f.start,now,reply.ack,reply.acks,reply.cursor,reply.age); }
                    catch (Exception ex) when (ex is IOException || ex is InvalidDataException || ex is FormatException || ex is ArgumentException)
                    {
                        Close("error.unavailable","Не удалось прочитать состояние боя.");
                        return;
                    }
                }
                if (frame?.players!=null && (Room.phase!="results" || phaseChanged)) Process(frame,reply,previous);
            }
            if (reply.relay!=null)
                foreach (var pair in reply.relay) if (pair!=null && peers?.Ready(pair.id)!=true) PeerInput(pair.id,pair.frame);
        }

        // A 20 Hz checkpoint often leaves the roster and draft unchanged. Publish
        // only observable changes, including countdown tenths and draft seconds.
        static bool SameRoom(SoloRoom a,SoloRoom b)
        {
            static bool SameList(string[] x,string[] y)
            {
                if (x==null || y==null) return x==y;
                if (x.Length!=y.Length) return false;
                for (int i=0;i<x.Length;i++) if (x[i]!=y[i]) return false;
                return true;
            }
            int scale=a.phase=="countdown" ? 10 : 1;
            if (a.phase!=b.phase || a.code!=b.code || a.host!=b.host ||
                a.map!=b.map || a.step!=b.step || a.fill!=b.fill || a.quick!=b.quick ||
                Ceiling(a.left*scale)!=Ceiling(b.left*scale) ||
                !SameList(a.picks,b.picks) || !SameList(a.choices,b.choices) ||
                a.players.Length!=b.players.Length) return false;
            for (int i=0;i<a.players.Length;i++)
            {
                var p=a.players[i];
                var q=b.players[i];
                if (p.id!=q.id || p.name!=q.name || p.skin!=q.skin || p.outfit!=q.outfit ||
                    p.bot!=q.bot || p.online!=q.online || p.direct!=q.direct ||
                    p.ready!=q.ready) return false;
            }
            return true;
        }

        void Process(MatchState frame,Reply reply,int previous)
        {
            // The checkpoint clock still advances for movement and cooldowns after victory.
            if (Room.phase=="play" && frame.winner!=null && !string.IsNullOrEmpty(reply.sim))
                frame.time=reply.roundTime;
            else if (Room.phase!="results") frame.winner=null;
            if (reply.eventRows!=null && reply.eventRows.Length>0)
            {
                var events=new List<BattleEvent>();
                foreach (var row in reply.eventRows)
                    if (row.rev>previous && row.events!=null) events.AddRange(row.events);
                frame.events=events.ToArray();
            }
            frame.events ??=Array.Empty<BattleEvent>();
            frame.shots ??=Array.Empty<ShotState>();
            frame.zones ??=Array.Empty<ZoneState>();
            Confirmed?.Invoke(frame);
            if (prediction==null) Present(frame);
            else
                foreach (var e in prediction.Confirm(frame.events,now)) if (!e.seen) feedback.Add(e);
        }

        void Present(MatchState frame)
        {
            int me=Array.FindIndex(frame.players,p=>p.id==Id);
            if (me<0) return;
            if (me>0) (frame.players[0],frame.players[me])=(frame.players[me],frame.players[0]);
            Frame?.Invoke(frame);
        }

        void SyncPeers()
        {
            PeerTotal=0;
            bool enabled=false,partner=false;
            foreach (var p in Room.players)
            {
                if (p.id==Id) enabled=p.direct;
                else if (!p.bot) { PeerTotal++; partner|=p.direct; }
            }
            if (!UsingTransport || !Direct || !enabled || !partner || Room.phase is not ("draft" or "countdown" or "play"))
            { DropPeers(); return; }
            peers ??=new PeerNetwork(transport,Id,PeerInput);
            peers.Sync(Room.players,round);
        }

        void PeerInput(string id,ControlFrame frame)
        {
            if (prediction==null || Room.phase!="play") return;
            prediction.Remote(id,frame?.Validate(round),now);
        }

        void DropPeers() { peers?.Dispose(); peers=null; }

        void CancelFlights()
        {
            foreach (var f in flights) f.request.Dispose();
            flights.Clear();
        }

        void Close(string key=null,string message=null,bool forget=true)
        {
            if (localPort==0 && forget && seat==saved)
            {
                saved=null;
                BrowserSession.Set(Token,null);
                BrowserSession.ForgetSeat();
            }
            Dispose();
            Left?.Invoke();
            if (message!=null) Error?.Invoke(key,message);
        }

        public void Dispose()
        {
            frameOpen=false;
            CancelFlights();
            DropPeers();
            transport?.Dispose();
            transport=null;
            ReleaseRelay();
            fallback=loggedAction=false;
            command=null;
            seat=null;
            prediction=null;
            ClearInput();
        }
    }
}
