using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace SpellBrawl.Tests
{
    // Real Unity Transport WebSocket loopback, including the UTP handshake and
    // reliable pipeline. No JSON mocks on the wire and no external processes.
    public sealed class PeerNetworkTests
    {
        static void Pump(UnityRoomHost host,Func<bool> until,params UnityRoomTransport[] players)
        {
            var timer=Stopwatch.StartNew();
            while (!until() && timer.Elapsed.TotalSeconds<5)
            {
                host.Update();
                foreach (var player in players)
                {
                    player.Update(timer.Elapsed.TotalSeconds);
                    Assert.IsFalse(player.Failed,"UTP connection closed unexpectedly");
                }
                Thread.Sleep(1);
            }
            Assert.IsTrue(until(),"Timed out waiting for a WebSocket response");
        }

        [Test]
        public void LoopbackReassemblesLargeUnicodeCheckpointsAndCorrelatesOverlappingPolls()
        {
            string snapshot=new string('Я',90213);
            using var host=new UnityRoomHost(body=>body+snapshot,0);
            using var client=new UnityRoomTransport("127.0.0.1",host.Port);
            using var a=client.Send("first",0);
            using var b=client.Send("second",0);
            Pump(host,()=>a.Done && b.Done,client);
            Assert.AreEqual("first"+snapshot,a.Response);
            Assert.AreEqual("second"+snapshot,b.Response);
        }

        [Test]
        public void CancelledRequestsDoNotConsumeLaterReplies()
        {
            using var host=new UnityRoomHost(body=>body,0);
            using var client=new UnityRoomTransport("127.0.0.1",host.Port);
            var cancelled=client.Send("cancelled",0);
            cancelled.Dispose();
            using var current=client.Send("ok",0);
            Pump(host,()=>current.Done,client);
            Assert.AreEqual("ok",current.Response);
            Assert.IsNull(cancelled.Response);
            Assert.Throws<InvalidOperationException>(()=>client.Send(new string('x',65537),0));
        }

        static string Seat(string id)
        {
            string code=id=="c" ? "OTHER" : "HOSTA";
            return $@"{{""id"":""{id}"",""round"":7,""room"":{{""phase"":""play"",""code"":""{code}"",
                ""players"":[{{""id"":""a"",""direct"":true}},{{""id"":""b"",""direct"":true}},
                    {{""id"":""c"",""direct"":true}},{{""id"":""d"",""direct"":false}}]}}}}";
        }

        [Test]
        public void RelayBindsSenderToRosterAndRejectsDuplicateWrongRoundAndCrossRoomInputs()
        {
            using var host=new UnityRoomHost(Seat,0);
            using var a=new UnityRoomTransport("127.0.0.1",host.Port);
            using var b=new UnityRoomTransport("127.0.0.1",host.Port);
            using var c=new UnityRoomTransport("127.0.0.1",host.Port);
            using var optedOut=new UnityRoomTransport("127.0.0.1",host.Port);
            using var ma=a.Send("a",0);
            using var mb=b.Send("b",0);
            using var mc=c.Send("c",0);
            using var md=optedOut.Send("d",0);
            Pump(host,()=>ma.Done && mb.Done && mc.Done && md.Done,a,b,c,optedOut);
            var received=new List<string>();
            b.Input+=received.Add;
            optedOut.Input+=_=>Assert.Fail("Opted-out player received an input");
            a.Input+=_=>Assert.Fail("Input from an opted-out player was forwarded");
            c.Input+=_=>Assert.Fail("Different room received an input");
            var frame=ControlFrame.Create(1,7,new MatchInput {x=1},Array.Empty<MatchInput>());
            optedOut.Relay(frame);
            a.Relay(frame);
            a.Relay(frame);
            a.Relay(ControlFrame.Create(2,8,new MatchInput(),Array.Empty<MatchInput>()));
            a.Relay(ControlFrame.Create(3,7,new MatchInput(),Array.Empty<MatchInput>()));
            Pump(host,()=>received.Count>=2,a,b,c,optedOut);
            Assert.AreEqual(2,received.Count);
            var packet=JObject.Parse(received[0]);
            CollectionAssert.AreEquivalent(new[] {"id","frame"},packet.Properties().Select(p=>p.Name));
            Assert.AreEqual("a",(string)packet["id"]);
            CollectionAssert.AreEquivalent(new[] {"n","round","x","z","ax","az","d","actions"},
                ((JObject)packet["frame"]).Properties().Select(p=>p.Name));
            StringAssert.Contains("\"n\":3",received[1]);

            // Reuse a connection in another room. Neither the old fan-out
            // group nor the first room's sequence should follow that socket.
            using var switched=a.Send("c",0);
            Pump(host,()=>switched.Done,a,b,c);
            a.Relay(ControlFrame.Create(4,7,new MatchInput(),Array.Empty<MatchInput>()));
            using var returned=a.Send("a",0);
            Pump(host,()=>returned.Done,a,b,c);
            a.Relay(frame);
            Pump(host,()=>received.Count>=3,a,b,c);
            Assert.AreEqual(3,received.Count);
            StringAssert.Contains("\"n\":1",received[2]);
        }
    }
}
