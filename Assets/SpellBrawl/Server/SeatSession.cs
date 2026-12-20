#if UNITY_EDITOR || !UNITY_WEBGL
using System;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace SpellBrawl.Server
{
    // Path-scoped browser backup only. Resume still authenticates against the room.
    static class SeatSession
    {
        const string Name="sbSeat";
        const int Lifetime=3*60*60, Limit=512;

        static bool SameOrigin(HttpListenerRequest req,string configured,out bool secure)
        {
            secure=false;
            string site=req.Headers["Sec-Fetch-Site"], origin=req.Headers["Origin"];
            if(site!=null && site!="same-origin" || string.IsNullOrEmpty(origin))return false;
            if(configured!=null)
            {
                if(!Uri.TryCreate(configured,UriKind.Absolute,out var expected) ||
                    expected.UserInfo.Length!=0 || expected.PathAndQuery!="/" || expected.Fragment.Length!=0 ||
                    !origin.Equals(expected.GetLeftPart(UriPartial.Authority),StringComparison.OrdinalIgnoreCase))
                    return false;
                if(expected.Scheme=="https")return secure=true;
            }
            // Never infer the public origin from untrusted Host or forwarding headers.
            int port=req.LocalEndPoint.Port;
            string suffix=port==80 ? "" : ":"+port;
            return origin=="http://127.0.0.1"+suffix || origin=="http://localhost"+suffix;
        }

        static bool Valid(string code,string key) =>
            Protocol.Code(code) && key!=null && Regex.IsMatch(key,@"\A[a-f0-9]{64}\z");

        static void Set(HttpListenerResponse res,string path,bool secure,string value)
        {
            string cookie=Name+"="+value+"; Path="+path+"; Max-Age="+(value.Length==0 ? 0 : Lifetime)
                +"; HttpOnly; SameSite=Strict"+(secure ? "; Secure" : "");
            res.AppendHeader("Set-Cookie",cookie);
        }

        static string Load(HttpListenerRequest req,string scope,long now)
        {
            try
            {
                string value=req.Cookies[Name]?.Value;
                if(string.IsNullOrEmpty(value) || value.Length>160)return "{}";
                string[] fields=Encoding.ASCII.GetString(Convert.FromBase64String(value)).Split('.');
                if(fields.Length==4 && fields[0]==scope && Valid(fields[1],fields[2]) &&
                    long.TryParse(fields[3],NumberStyles.None,CultureInfo.InvariantCulture,out long expiry) &&
                    expiry>now && expiry<=now+Lifetime)
                    return new JObject { ["code"]=fields[1], ["key"]=fields[2] }.ToString(Formatting.None);
            }
            catch(FormatException) { }
            return "{}";
        }

        public static async Task Handle(HttpListenerRequest req,HttpListenerResponse res,string origin,CancellationToken cancel)
        {
            res.Headers["Cache-Control"]="private, no-store";
            res.Headers["Pragma"]="no-cache";
            res.ContentType="application/json; charset=utf-8";
            string path=req.RawUrl;
            if(!Regex.IsMatch(path,@"\A/seat/[a-f0-9]{32}\z")){res.StatusCode=404;return;}
            if(req.HttpMethod!="POST"){res.StatusCode=405;return;}
            if(!SameOrigin(req,origin,out bool secure)){res.StatusCode=403;return;}
            if(!string.Equals(req.ContentType?.Split(';')[0].Trim(),"application/json",StringComparison.OrdinalIgnoreCase))
            {res.StatusCode=415;return;}
            if(req.ContentLength64>Limit){res.StatusCode=413;return;}
            var bytes=new byte[Limit+1];
            int length=0,n;
            while((n=await req.InputStream.ReadAsync(bytes,length,bytes.Length-length,cancel))!=0)
            {
                length+=n;
                if(length>Limit){res.StatusCode=413;return;}
            }

            JObject msg;
            try { msg=Protocol.Parse(new UTF8Encoding(false,true).GetString(bytes,0,length)); }
            catch(Exception e) when(e is JsonException || e is Rule || e is DecoderFallbackException)
            {res.StatusCode=400;return;}

            string scope=path.Substring("/seat/".Length), reply="{}";
            string op=msg.Str("op"),code=msg.Str("code"),key=msg.Str("key");
            long now=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            if(op=="save" && msg.Count==3 && Valid(code,key))
            {
                string data=scope+"."+code+"."+key+"."+(now+Lifetime).ToString(CultureInfo.InvariantCulture);
                Set(res,path,secure,Convert.ToBase64String(Encoding.ASCII.GetBytes(data)));
            }
            else if((op=="load" || op=="clear") && (msg.Count==1 || msg.Count==3 && code=="" && key==""))
            {
                if(op=="clear")Set(res,path,secure,"");
                else reply=Load(req,scope,now);
            }
            else {res.StatusCode=400;return;}

            byte[] body=Encoding.UTF8.GetBytes(reply);
            res.ContentLength64=body.Length;
            await res.OutputStream.WriteAsync(body,0,body.Length,cancel);
        }
    }
}
#endif
