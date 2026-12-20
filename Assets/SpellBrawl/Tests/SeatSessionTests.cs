using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using NUnit.Framework;
using SpellBrawl.Server;

namespace SpellBrawl.Tests
{
    public sealed class SeatSessionTests
    {
        const string Origin="https://play.example.org";
        const string First="/seat/0123456789abcdef0123456789abcdef";
        const string Second="/seat/abcdef0123456789abcdef0123456789";
        const string Load="{\"op\":\"load\"}";
        const string Clear="{\"op\":\"clear\",\"code\":\"\",\"key\":\"\"}";

        static string Seat(char key) => "{\"code\":\"ABC23\",\"key\":\""+new string(key,64)+"\"}";
        static string Save(char key) => "{\"op\":\"save\","+Seat(key).Substring(1);

        // Run the real HTTP handler without a Unity scene or a room server.
        sealed class Host : IDisposable
        {
            readonly WebHost server;
            readonly HttpClient client;
            public readonly string Address;

            public Host(string origin=Origin+"/")
            {
                var socket=new TcpListener(IPAddress.Loopback,0);
                socket.Start();
                ushort port=(ushort)((IPEndPoint)socket.LocalEndpoint).Port;
                socket.Stop();
                Address="http://127.0.0.1:"+port;
                server=new WebHost(Path.GetTempPath(),port,_=>throw new InvalidOperationException(),origin);
                client=new HttpClient(new HttpClientHandler { UseCookies=false, UseProxy=false })
                    { BaseAddress=new Uri(Address), Timeout=TimeSpan.FromSeconds(5) };
            }

            public (string body,string cookie) Send(string json,string path=First,string cookie=null,
                string origin=Origin,string site="same-origin",int status=200,string type="application/json",string method="POST")
            {
                using var req=new HttpRequestMessage(new HttpMethod(method),path);
                if(method=="POST")req.Content=new StringContent(json,Encoding.UTF8,type);
                if(origin!=null)req.Headers.TryAddWithoutValidation("Origin",origin);
                if(site!=null)req.Headers.TryAddWithoutValidation("Sec-Fetch-Site",site);
                if(!string.IsNullOrEmpty(cookie))req.Headers.TryAddWithoutValidation("Cookie",cookie);
                using var response=client.SendAsync(req).GetAwaiter().GetResult();
                Assert.AreEqual(status,(int)response.StatusCode);
                Assert.IsTrue(response.Headers.CacheControl?.NoStore==true);
                Assert.IsFalse(response.Headers.Contains("Access-Control-Allow-Origin"));
                string body=response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                string set=response.Headers.TryGetValues("Set-Cookie",out var values) ? values.Single() : null;
                if(status!=200)
                {
                    Assert.IsNull(set);
                    Assert.IsEmpty(body);
                }
                return (body,set);
            }

            public void Dispose()
            {
                client.Dispose();
                server.Dispose();
            }
        }

        [Test]
        public void TwoPlayersInOneCookieJarCanReloadAndClearIndependently()
        {
            using var host=new Host();
            var jar=new CookieContainer();
            var a=new Uri(Origin+First);
            var b=new Uri(Origin+Second);
            Assert.AreEqual("{}",host.Send(Load).body);
            var first=host.Send(Save('a'));
            Assert.AreEqual("{}",first.body);
            foreach(string attr in new[]{"Path="+First,"HttpOnly","SameSite=Strict","Secure","Max-Age=10800"})
                StringAssert.Contains(attr,first.cookie);
            Assert.IsFalse(first.cookie.Contains(new string('a',64)) || first.cookie.Contains("Domain="));
            jar.SetCookies(a,first.cookie);
            jar.SetCookies(b,host.Send(Save('b'),Second).cookie);
            Assert.IsEmpty(jar.GetCookieHeader(new Uri(Origin+"/api")));
            Assert.IsEmpty(jar.GetCookieHeader(new Uri(Origin+"/ws")));
            Assert.IsEmpty(jar.GetCookieHeader(new Uri("http://play.example.org"+First)));
            Assert.AreEqual(Seat('a'),host.Send(Clear.Replace("clear","load"),First,jar.GetCookieHeader(a)).body);
            Assert.AreEqual("{}",host.Send(Load,Second,jar.GetCookieHeader(a)).body);
            var clear=host.Send(Clear,First,jar.GetCookieHeader(a));
            Assert.AreEqual("{}",clear.body);
            StringAssert.Contains("Max-Age=0",clear.cookie);
            jar.SetCookies(a,clear.cookie);
            Assert.AreEqual("{}",host.Send(Load,First,jar.GetCookieHeader(a)).body);
            Assert.AreEqual(Seat('b'),host.Send(Load,Second,jar.GetCookieHeader(b)).body);
        }

        [Test]
        public void SameOriginJsonPostOnly()
        {
            using var host=new Host();
            foreach(string origin in new[]{null,"null",Origin+".test","http://play.example.org",Origin+":444",host.Address})
                host.Send(Save('b'),origin:origin,status:403);
            foreach(string site in new[]{"cross-site","same-site","none"})
                host.Send(Clear,site:site,status:403);
            host.Send(Load,type:"text/plain",status:415);
            host.Send(Load,method:"OPTIONS",status:405);
            host.Send(Load,method:"GET",status:405);
            host.Send(Load,site:null);
        }

        [Test]
        public void LocalDevelopmentUsesLoopbackAndTheListeningPort()
        {
            using var host=new Host(null);
            var saved=host.Send(Save('a'),origin:host.Address);
            Assert.IsFalse(saved.cookie.Contains("Secure"));
            host.Send(Load,origin:host.Address.Replace("127.0.0.1","localhost"));
            host.Send(Load,origin:"http://localhost:1",status:403);
            host.Send(Load,origin:Origin,status:403);
        }

        [Test]
        public void MalformedDataCannotSetOrReflectCookies()
        {
            using var host=new Host();
            foreach(string path in new[]{First+"a",First.Substring(0,First.Length-1),First.Replace("abc","ABC"),First+"/",First+"?x=1"})
                host.Send(Save('a'),path,status:404);
            foreach(string json in new[]{"","[]","{}","{","{\"op\":\"clear\",\"op\":\"load\"}",Save('A'),
                Save('a').Replace("ABC23","ABC01"),Save('a').Replace("ABC23","ABC\\r\\n"),
                Save('a').Replace("aaaa","aaa"),Save('a').Replace("}",",\"extra\":1}"),Load+"{}"})
                host.Send(json,status:400);
            host.Send(new string(' ',513),status:413);
            string cookie=host.Send(Save('a')).cookie.Split('=')[0]+"=";
            Assert.AreEqual("{}",host.Send(Load,cookie:cookie+"!not-base64").body);
            string expired=First.Substring(6)+".ABC23."+new string('a',64)+".1000000000";
            Assert.AreEqual("{}",host.Send(Load,cookie:cookie+Convert.ToBase64String(Encoding.ASCII.GetBytes(expired))).body);
        }
    }
}
