#if UNITY_EDITOR || !UNITY_WEBGL
using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace SpellBrawl.Server
{
    // HTTP serves a built Unity player and provides a fallback for networks
    // that block WebSockets. The background tasks never access Unity objects.
    public sealed class WebHost : IDisposable
    {
        readonly HttpListener listener=new HttpListener();
        readonly ConcurrentQueue<(string body,TaskCompletionSource<string> reply)> pending = new();
        readonly CancellationTokenSource stop=new CancellationTokenSource();
        readonly string root,origin;
        readonly Func<string,string> exchange;
        int outstanding;

        public WebHost(string path,ushort port,Func<string,string> exchange,string origin=null)
        {
            root=Path.GetFullPath(path);
            this.origin=origin;
            this.exchange=exchange;
            listener.Prefixes.Add("http://127.0.0.1:"+port+"/");
            listener.Start();
            _=Task.Run(Accept);
        }

        public void Update()
        {
            for(int i=0;i<256 && pending.TryDequeue(out var item);i++)
            {
                if(item.reply.Task.IsCompleted)continue;
                try {item.reply.TrySetResult(exchange(item.body));}
                catch(Exception e){item.reply.TrySetException(e);}
            }
        }

        async Task Accept()
        {
            while(!stop.IsCancellationRequested)
            {
                try
                {
                    var context=await listener.GetContextAsync();
                    if(Interlocked.Increment(ref outstanding)>128)
                    {
                        Interlocked.Decrement(ref outstanding);
                        context.Response.StatusCode=503;
                        context.Response.Close();
                    }
                    else _=Handle(context);
                }
                catch(HttpListenerException) { if(!listener.IsListening)return; }
                catch(ObjectDisposedException) { return; }
            }
        }

        async Task Handle(HttpListenerContext context)
        {
            var req=context.Request;
            var res=context.Response;
            try
            {
                res.Headers["X-Content-Type-Options"]="nosniff";
                res.Headers["Referrer-Policy"]="no-referrer";
                res.Headers["Cache-Control"]="no-cache";
                string route=req.Url.AbsolutePath;
                if(route.StartsWith("/seat/",StringComparison.Ordinal))
                {
                    await SeatSession.Handle(req,res,origin,stop.Token);
                    return;
                }
                if(route=="/api" || route=="/metrics")
                {
                    res.Headers["Cache-Control"]="no-store";
                    if(req.HttpMethod!="POST" || req.ContentType?.Split(';')[0]!="application/json"){res.StatusCode=405;return;}
                    if(req.Headers["Sec-Fetch-Site"]=="cross-site"){res.StatusCode=403;return;}
                    if(req.ContentLength64>65536){res.StatusCode=413;return;}
                    using var bytes=new MemoryStream();
                    byte[] buf=new byte[4096];
                    int n;
                    while((n=await req.InputStream.ReadAsync(buf,0,buf.Length,stop.Token))!=0)
                    {
                        if(bytes.Length+n>65536){res.StatusCode=413;return;}
                        bytes.Write(buf,0,n);
                    }
                    string body=Encoding.UTF8.GetString(bytes.ToArray());
                    if(route=="/metrics")body="{\"t\":\"metrics\",\"payload\":"+body+"}";
                    var answer=new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
                    pending.Enqueue((body,answer));
                    using var timeout=CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
                    timeout.CancelAfter(5500);
                    using var reg=timeout.Token.Register(()=>answer.TrySetCanceled());
                    string reply=await answer.Task;
                    if(route=="/metrics")
                    {
                        res.StatusCode=reply.Contains("\"ok\":true") ? 204 : 400;
                        return;
                    }
                    res.ContentType="application/json; charset=utf-8";
                    var data=Encoding.UTF8.GetBytes(reply);
                    res.ContentLength64=data.Length;
                    await res.OutputStream.WriteAsync(data,0,data.Length);
                    return;
                }
                if(req.HttpMethod!="GET" && req.HttpMethod!="HEAD"){res.StatusCode=405;return;}
                if(route=="/")route="/index.html";
                if(route!="/index.html" && route!="/spell-brawl-duel.jpg" && !route.StartsWith("/Build/",StringComparison.Ordinal)
                    && !route.StartsWith("/TemplateData/",StringComparison.Ordinal) && !route.StartsWith("/StreamingAssets/",StringComparison.Ordinal))
                {res.StatusCode=404;return;}
                string path=Path.GetFullPath(Path.Combine(root,Uri.UnescapeDataString(route.Substring(1))));
                if(!path.StartsWith(root+Path.DirectorySeparatorChar,StringComparison.Ordinal) || !File.Exists(path)){res.StatusCode=404;return;}
                res.ContentType=Path.GetExtension(path) switch
                {
                    ".html"=>"text/html; charset=utf-8",".wasm"=>"application/wasm",".js"=>"text/javascript",
                    ".css"=>"text/css",".png"=>"image/png",".jpg"=>"image/jpeg",".webp"=>"image/webp",
                    ".json"=>"application/json",_=>"application/octet-stream"
                };
                if(route=="/index.html")
                {
                    string tags=Share.Markup(origin ?? req.Url.GetLeftPart(UriPartial.Authority),req.QueryString["room"],req.QueryString["lang"]);
                    byte[] html=Encoding.UTF8.GetBytes(Share.Inject(File.ReadAllText(path),tags));
                    res.ContentLength64=html.Length;
                    if(req.HttpMethod=="GET")await res.OutputStream.WriteAsync(html,0,html.Length);
                }
                else
                {
                    using var stream=File.OpenRead(path);
                    res.ContentLength64=stream.Length;
                    if(req.HttpMethod=="GET")await stream.CopyToAsync(res.OutputStream);
                }
            }
            catch(Exception e) when(e is IOException || e is HttpListenerException || e is ObjectDisposedException || e is OperationCanceledException)
            {
                try {res.StatusCode=503;} catch(InvalidOperationException) {}
            }
            catch(Exception)
            {
                try {res.StatusCode=500;} catch(InvalidOperationException) {}
            }
            finally
            {
                Interlocked.Decrement(ref outstanding);
                try {res.Close();} catch(Exception e) when(e is HttpListenerException || e is ObjectDisposedException || e is IOException) {}
            }
        }

        public void Dispose()
        {
            stop.Cancel();
            listener.Close();
            while(pending.TryDequeue(out var item))item.reply.TrySetCanceled();
        }
    }
}
#endif
