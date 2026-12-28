using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SpellBrawl.Server;

namespace SpellBrawl.Tests
{
    // Test the authority on the player's machine without making a Relay allocation.
    public sealed class RelayArenaTests
    {
        const string Code="A01XYZ";
        static string Request(int seat,string action,string code=Code,object fields=null)
        {
            var packet=fields==null ? new JObject() : JObject.FromObject(fields);
            packet["t"]=action;
            packet["name"]="Mage "+seat;
            packet["key"]=(seat+1).ToString("x64");
            packet["protocol"]=2;
            if (code!=null) packet["code"]=code;
            return packet.ToString(Formatting.None);
        }

        static JToken Local(UnityArenaServer server,string action,object fields=null) =>
            JObject.Parse(server.Exchange(Request(0,action,fields:fields)));

        static JToken Remote(UnityArenaServer server,string action,object fields=null) =>
            JObject.Parse(server.ExchangeGuest(Request(1,action,fields:fields)));

        [TestCase("")]
        [TestCase("ABCDE")]
        [TestCase("ABCDE!")]
        [TestCase("abcdef")]
        [TestCase("A01XYZ\n")]
        [TestCase("ABCDEFGHIJKLM")]
        public void RejectsNonCanonicalAllocationCode(string code)
        {
            Assert.Throws<ArgumentException>(()=>new UnityArenaServer(directory:"",relayCode:code));
        }

        [TestCase(Code)]
        [TestCase("0123456789AB")]
        public void FixedAllocationIsNeverWrittenToServerStorage(string code)
        {
            string path=Path.Combine(Path.GetTempPath(),"relay-"+Guid.NewGuid().ToString("N"));
            using (var server=new UnityArenaServer(directory:path,relayCode:code))
            {
                string create=Request(0,"create",code);
                var room=JObject.Parse(server.Exchange(create)).Field("room");
                Assert.AreEqual(code,room.Str("code"));
                Assert.AreEqual(room.Str("host"),JObject.Parse(server.Exchange(create)).Str("id"));
                server.Flush();
            }
            Assert.IsFalse(Directory.Exists(path));
            using var next=new UnityArenaServer(directory:"",relayCode:code);
            var attempt=JObject.Parse(next.ExchangeGuest(Request(1,"join",code)));
            Assert.AreEqual("error.roomMissing",attempt.Str("messageKey"));
        }

        [TestCase(null)]
        [TestCase("A01XY2")]
        [TestCase("abc321")]
        [TestCase(" A01XYZ ")]
        [TestCase("ABCDE")]
        public void BothRolesMustSupplyTheAllocatedCode(string wrongCode)
        {
            using var server=new UnityArenaServer(directory:"",relayCode:Code);
            Assert.AreEqual("error.roomCode",JObject.Parse(server.Exchange(Request(0,"create",wrongCode))).Str("messageKey"));
            Assert.AreEqual(Code,Local(server,"create").Field("room").Str("code"));
            Assert.AreEqual("error.roomCode",JObject.Parse(server.ExchangeGuest(Request(1,"join",wrongCode))).Str("messageKey"));
            Assert.IsTrue(JObject.Parse(server.ExchangeGuest(Request(1,"resume",wrongCode))).Flag("expired"));
            Assert.AreEqual(1,Local(server,"sync").Field("room").Items("players").Count());
        }

        [TestCase("create","error.hostOnly")]
        [TestCase("settings","error.hostOnly")]
        [TestCase("start","error.hostOnly")]
        [TestCase("lobby","error.hostOnly")]
        [TestCase("signal","error.command")]
        [TestCase("metrics","error.command")]
        [TestCase("ping","error.command")]
        [TestCase("team","error.command")]
        [TestCase("unknown","error.command")]
        public void GuestCommandsAreExplicitlyLimited(string action,string expected)
        {
            using var server=new UnityArenaServer(()=>100,"",Code);
            Local(server,"create");
            var guest=Remote(server,"join");
            var denied=Remote(server,action,new {payload=new {goal="sb_room",role="host"}});
            Assert.AreEqual(expected,denied.Str("messageKey"));
            Assert.AreEqual(guest.Integer("rev"),Local(server,"sync").Integer("rev"));
        }

        [Test]
        public void RemotePeerCannotUseHostCredentialOrInheritTheAllocation()
        {
            double now=100;
            using var server=new UnityArenaServer(()=>now,"",Code);
            var host=Local(server,"create");
            Remote(server,"join");
            foreach (string command in new[] {"join","resume","sync","leave","direct","pick"})
                Assert.AreEqual("error.credentials",JObject.Parse(server.ExchangeGuest(Request(0,command))).Str("messageKey"));
            now+=10;
            Assert.AreEqual(host.Str("id"),Remote(server,"sync").Field("room").Str("host"));
            Assert.IsTrue(Local(server,"leave").Flag("left"));
            Assert.IsTrue(Remote(server,"resume").Flag("expired"));
        }

        [Test]
        public void TwoPlayersCanDraftPlayAndResumeThroughSeparateEntryPoints()
        {
            double now=100;
            using var server=new UnityArenaServer(()=>now,"",Code);
            Assert.AreEqual("error.mode",Local(server,"create",new {mode="teams"}).Str("messageKey"));
            Assert.AreEqual("error.roomMissing",Remote(server,"join").Str("messageKey"));
            Local(server,"create",new {fill=false});
            var guest=Remote(server,"join");
            Assert.IsNotNull(guest.Str("id"));
            Assert.AreEqual("ffa",guest.Field("room").Str("mode"));
            Assert.AreEqual("error.mode",Local(server,"settings",new {mode="teams",fill=true}).Str("messageKey"));
            Assert.AreEqual("error.command",Local(server,"team").Str("messageKey"));
            Assert.AreEqual(guest.Integer("rev"),Local(server,"sync").Integer("rev"));
            Assert.IsNull(Remote(server,"direct",new {direct=true}).Str("error"));
            Assert.IsNull(Local(server,"settings",new {mode="ffa",fill=false}).Str("error"));
            Assert.AreEqual("draft",Local(server,"start").Field("room").Str("phase"));
            for (int step=0;step<7;++step)
            {
                string a=(string)Local(server,"sync").Field("room").Items("choices").First();
                string b=(string)Remote(server,"sync").Field("room").Items("choices").First();
                Assert.IsNull(Local(server,"pick",new {step,id=a}).Str("error"));
                Assert.IsNull(Remote(server,"pick",new {step,id=b}).Str("error"));
                now+=.2;
            }
            now+=2.6;
            Local(server,"sync");
            Remote(server,"sync");
            now+=.4;
            Assert.AreEqual("play",Local(server,"sync").Field("room").Str("phase"));
            now+=.08;
            var input=Remote(server,"sync",new {cursor=42,actions=new[] {new {seq=1,jump=true}}});
            Assert.AreEqual(1,input.Integer("ack"));
            var resumed=Remote(server,"resume");
            Assert.AreEqual(guest.Str("id"),resumed.Str("id"));
            Assert.AreEqual(1,resumed.Integer("ack"));
            Assert.IsNotEmpty(resumed.Str("sim"));
            Assert.IsTrue(Remote(server,"leave").Flag("left"));
        }

        [Test]
        public void DedicatedServerKeepsItsOwnFiveCharacterCodesAndExchange()
        {
            using var server=new UnityArenaServer(directory:"");
            string code=Local(server,"create").Field("room").Str("code");
            Assert.AreEqual(5,code.Length);
            Assert.AreEqual("error.credentials",JObject.Parse(server.ExchangeGuest(Request(1,"join",code))).Str("messageKey"));
            Assert.AreEqual(code,JObject.Parse(server.Exchange(Request(1,"join",code))).Field("room").Str("code"));
            Assert.AreEqual("error.roomCode",JObject.Parse(server.Exchange(Request(1,"join",Code))).Str("messageKey"));
        }
    }
}
