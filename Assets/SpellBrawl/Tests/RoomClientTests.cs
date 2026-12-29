using System;
using NUnit.Framework;
using UnityEngine;

namespace SpellBrawl.Tests
{
    // Transport fixtures exercise Unity's real JSON codec without a live server.
    public sealed class RoomClientTests
    {
        const string Pref="spellbrawl.api";
        string previous;
        int requests;
        RoomClient client;
        Response response;
        Request last;

        sealed class Response : RoomClient.IRequest
        {
            public bool Done { get; set; } = true;
            public string Body;
            string RoomClient.IRequest.Response => Body;
            public void Dispose() { }
        }

        [Serializable]
        sealed class Request
        {
            public string key="", code="", op="", t="", id="";
            public int protocol=0, step=0, since=0;
            public bool fill=false;
            public long cursor=0;
            public MatchInput[] actions=null;
        }

        [Test]
        public void SessionScopeSeparatesInvitationsButIgnoresLanguageAndGallery()
        {
            string server="https://play.example.org/api";
            string Id(string query) => BrowserSession.ScopeId(server,"https://play.example.org/?"+query);
            string room=Id("room=ABCDE");
            Assert.AreEqual(room, Id("lang=en&room=abcde&scene=models"));
            Assert.AreNotEqual(room, Id(""));
            Assert.AreNotEqual(room, Id("room=ABCDE&seat=second"));
            Assert.AreNotEqual(room, Id("room=BCDEF"));
            StringAssert.IsMatch("^[0-9a-f]{32}$",room);
        }

        RoomClient Client() => new RoomClient((url,body) =>
        {
            Assert.AreEqual("http://127.0.0.1:4174/api",url);
            StringAssert.DoesNotContain("\"mode\":",body);
            StringAssert.DoesNotContain("\"team\":",body);
            ++requests;
            last=JsonUtility.FromJson<Request>(body);
            return response=new Response();
        });

        [SetUp]
        public void SetUp()
        {
            previous=PlayerPrefs.HasKey(Pref) ? PlayerPrefs.GetString(Pref) : null;
            RoomClient.Endpoint="http://127.0.0.1:4174/";
            requests=0;
            client=Client();
        }

        [TearDown]
        public void TearDown()
        {
            client.Dispose();
            if (previous==null) PlayerPrefs.DeleteKey(Pref);
            else PlayerPrefs.SetString(Pref,previous);
        }

        static string Reply(string phase,int rev,int ack=0)
        {
            return $@"{{""id"":""guest"",""ack"":{ack},""rev"":{rev},
                ""room"":{{""code"":""ABC23"",""phase"":""{phase}"",""host"":""guest"",""left"":12,
                          ""players"":[{{""id"":""other""}},{{""id"":""guest""}}]}},
                ""frame"":{{""players"":[{{""id"":""other""}},{{""id"":""guest""}}],
                           ""shots"":[],""zones"":[],""events"":[{{""kind"":""shoot"",""owner"":""guest"",""seq"":1}}],
                           ""winner"":null}}}}";
        }

        void End(double now)
        {
            bool left=false;
            client.Left+=()=>left=true;
            client.Leave();
            client.Update(now);
            Assert.AreEqual("leave",last.t);
            response.Body=@"{""left"":true}";
            client.Update(now+.01);
            Assert.IsTrue(left);
            Assert.IsFalse(RoomClient.CanResume);
        }

        [Test]
        public void ExplicitCreateRetriesOnceWithSameOperationAndReturnsToLobby()
        {
            client.Update(0);
            Assert.AreEqual(0,requests);
            client.Create("Mage",2,63);
            client.Update(.01);
            Assert.AreEqual("create",last.t);
            Assert.AreEqual(2,last.protocol);
            Assert.IsTrue(last.fill);
            StringAssert.IsMatch("^[a-f0-9]{64}$",last.key);
            string op=last.op;
            client.Update(.02); // failed connection
            Assert.IsTrue(client.Reconnecting);
            client.Update(.5);
            Assert.AreEqual(op,last.op);
            response.Body=Reply("lobby",1);
            client.Update(.51);
            Assert.IsTrue(client.IsHost);
            Assert.IsFalse(client.Reconnecting);
            client.Settings(false);
            client.Update(.52);
            Assert.AreEqual("settings",last.t);
            Assert.IsFalse(last.fill);
            response.Body=Reply("lobby",2);
            client.Update(.53);
            client.Start();
            client.Update(.54);
            Assert.AreEqual("start",last.t);
            response.Body=Reply("draft",3);
            client.Update(.55);
            Assert.AreEqual(11,client.Remaining(1.55),.001);
            client.Pick(0,"dash",.56);
            client.Update(.56);
            Assert.AreEqual("dash",last.id);
            Assert.AreEqual(0,last.step);
            response.Body=Reply("results",4);
            client.Update(.57);
            client.Lobby();
            client.Update(.58);
            Assert.AreEqual("lobby",last.t);
            response.Body=Reply("lobby",5);
            client.Update(.59);
            End(.60);
        }

        [TestCase(131,0,132,5)]
        [TestCase(133,0,155,4)]
        public void HeroCodesKeepTheirPalettesWhenTheClientReordersPlayers(
            int hostCode,int hostSkin,int guestCode,int guestSkin)
        {
            client.Join("ABC23","Guest",guestSkin,guestCode);
            client.Update(0);
            string players = $@"[{{""id"":""other"",""outfit"":{hostCode},""skin"":3}},
                                 {{""id"":""guest"",""outfit"":{guestCode},""skin"":3}}]";
            response.Body = $@"{{""id"":""guest"",""rev"":1,
                ""room"":{{""code"":""ABC23"",""phase"":""play"",""host"":""other"",""players"":{players}}},
                ""frame"":{{""players"":{players}}}}}";
            MatchState frame = null;
            client.Frame += state => frame = state;
            client.Update(.01);
            var seats = client.Room.players;
            Assert.AreEqual((hostCode,hostSkin),(seats[0].outfit,seats[0].skin));
            Assert.AreEqual((guestCode,guestSkin),(seats[1].outfit,seats[1].skin));
            Assert.NotNull(frame);
            Assert.AreEqual((guestCode,guestSkin),(frame.players[0].outfit,frame.players[0].skin));
            Assert.AreEqual((hostCode,hostSkin),(frame.players[1].outfit,frame.players[1].skin));
            End(.02);
        }

        [Test]
        public void ServerFramesFollowLocalPlayerAndOnlyReplayUnconfirmedInputs()
        {
            int frames=0;
            client.Frame+=frame=>
            {
                ++frames;
                Assert.AreEqual("guest",frame.players[0].id);
                Assert.AreEqual((170,3),(frame.players[0].outfit,frame.players[0].skin));
                Assert.AreEqual("shoot",frame.events[0].kind);
                Assert.IsNull(frame.winner);
            };
            client.Join("abc23","Guest",0,0);
            client.Update(0);
            Assert.AreEqual("ABC23",last.code);
            response.Body=Reply("play",1);
            client.Update(.01);
            Assert.AreEqual("other",client.Room.players[0].id);
            Assert.AreEqual((170,3),(client.Room.players[0].outfit,client.Room.players[0].skin));
            var input=new MatchInput { ax=1, cast=1 };
            client.Input(input);
            input.ax=-1;
            client.Update(.02);
            Assert.AreEqual(1,last.actions[0].ax);
            Assert.AreEqual(1,last.actions[0].seq);
            Assert.AreEqual(1,last.since);
            response.Body=Reply("play",1);
            client.Update(.03);
            Assert.AreEqual(1,frames);
            client.Update(.09);
            Assert.AreEqual(1,last.actions.Length);
            response.Body=Reply("play",2,1);
            client.Update(.10);
            Assert.AreEqual(2,frames);
            client.Update(.16);
            Assert.IsEmpty(last.actions);
            response.Body=Reply("play",2,1);
            client.Update(.17);
            long cursor=last.cursor;
            string key=last.key;
            client.Dispose();
            RoomClient.Endpoint="https://example.invalid/api";
            Assert.IsFalse(RoomClient.CanResume);
            RoomClient.Endpoint="http://127.0.0.1:4174/api";
            client=Client();
            client.Resume();
            client.Update(.20);
            Assert.AreEqual("resume",last.t);
            Assert.AreEqual(key,last.key);
            Assert.Greater(last.cursor,cursor);
            response.Body=Reply("play",3,1);
            client.Update(.21);
            End(.22);
        }

        [Test]
        public void InputBetweenReceiveAndFlushIsPredictedAndSentInTheSameFrame()
        {
            client.Join("ABC23","Guest",0,0);
            client.Update(0);
            var sim=Match.CreateSeeded(new[]{new Player {id="guest"},new Player {id="other"}},17);
            response.Body=Reply("play",1).Insert(1,"\"round\":1,\"sim\":\""+Checkpoint.Encode(sim)+"\",");
            int previews=0;
            client.Frame+=frame=>
            {
                if (Array.Exists(frame.events,e=>e.kind=="jump" && e.predicted)) previews++;
            };
            client.BeginFrame(.035);
            Assert.IsTrue(client.Predicting);
            client.Input(new MatchInput {jump=true});
            Assert.AreEqual(1,requests);
            client.EndFrame();
            client.EndFrame(); // LateUpdate fallback after the renderer
            Assert.AreEqual(2,requests);
            Assert.AreEqual(1,previews);
            Assert.IsTrue(last.actions[0].jump);
            response.Body=Reply("play",1);
            client.Update(.04);
            End(.05);
        }

        [Test]
        public void LostPollKeepsOriginalAndQueuedActionsUntilAckOrPhaseChange()
        {
            client.Join("ABC23","Guest",0,0);
            client.Update(0);
            response.Body=Reply("play",1);
            client.Update(.01);
            client.Input(new MatchInput { ax=1, cast=1 });
            client.Update(.02);
            Assert.AreEqual(1,last.actions.Length);
            // A jump is pressed before the response to the first cast arrives.
            client.Input(new MatchInput { ax=-1, jump=true });
            client.Update(.03); // no response
            Assert.IsTrue(client.Reconnecting);
            client.Update(.4);
            Assert.AreEqual(2,last.actions.Length);
            Assert.AreEqual(1,last.actions[0].seq);
            Assert.AreEqual(1,last.actions[0].ax);
            Assert.AreEqual(2,last.actions[1].seq);
            Assert.AreEqual(-1,last.actions[1].ax);
            Assert.IsTrue(last.actions[1].jump);
            response.Body=Reply("play",2,1);
            client.Update(.41);
            client.Update(.46);
            Assert.AreEqual(1,last.actions.Length);
            Assert.AreEqual(2,last.actions[0].seq);
            response.Body=@"{""retry"":true}";
            client.Update(.47);
            client.Update(.83);
            Assert.AreEqual(1,last.actions.Length);
            Assert.AreEqual(2,last.actions[0].seq);
            response.Body=Reply("results",3,1);
            client.Update(.84);
            client.Lobby();
            client.Update(.85);
            Assert.IsEmpty(last.actions);
            response.Body=Reply("lobby",4);
            client.Update(.86);
            End(.87);
        }

        [Test]
        public void LeaveWaitsForOutstandingSyncAndRetriesTheSameOperation()
        {
            bool left=false;
            client.Left+=()=>left=true;
            client.Join("ABC23","Guest",0,0);
            client.Update(0);
            response.Body=Reply("play",1);
            client.Update(.01);
            client.Update(.06);
            Assert.AreEqual("sync",last.t);
            client.Leave();
            response.Body=Reply("play",2);
            client.Update(.07);
            Assert.AreEqual("leave",last.t);
            string op=last.op;
            client.Update(.08); // leave response lost
            Assert.IsFalse(left);
            Assert.IsTrue(client.Busy);
            client.Update(.45);
            Assert.AreEqual("leave",last.t);
            Assert.AreEqual(op,last.op);
            response.Body=@"{""left"":true}";
            client.Update(.46);
            Assert.IsTrue(left);
            Assert.IsFalse(RoomClient.CanResume);
        }

        [Test]
        public void OlderServerCannotOpenAnUnsupportedRoom()
        {
            client.Join("ABC23","Guest",0,0);
            client.Update(0);
            bool left=false;
            string error=null;
            client.Left+=()=>left=true;
            client.Error+=(key,message)=>error=key;
            client.RoomChanged+=_=>Assert.Fail("Incompatible lobby reached the client");
            response.Body=Reply("lobby",1).Replace("\"phase\":","\"mode\":\"teams\",\"phase\":");
            client.Update(.01);
            Assert.IsTrue(left);
            Assert.AreEqual("error.mode",error);
            Assert.IsNull(client.Id);
        }

        [Test]
        public void ExpiredSessionReturnsToMenuBeforeDisplayingServerError()
        {
            client.Join("ABC23","Guest",0,0);
            client.Update(0);
            bool left=false;
            string error=null;
            client.Left+=()=>left=true;
            client.Error+=(key,message)=>{ Assert.IsTrue(left); error=key; };
            response.Body=@"{""error"":""closed"",""messageKey"":""error.roomClosed"",""expired"":true}";
            client.Update(.01);
            client.Update(10);
            Assert.AreEqual("error.roomClosed",error);
            Assert.AreEqual(1,requests);
        }

        [TestCase("https://arena.example/?room=abc23&lang=en","ABC23")]
        [TestCase("https://arena.example/?lang=en&room=ABCDE","ABCDE")]
        [TestCase("https://arena.example/?room=12345","")]
        [TestCase("https://arena.example/?room=AB%23CD","")]
        [TestCase("https://arena.example/?message=room%3DABCDE","")]
        public void InvitationsReadOnlyValidRoomParameters(string url,string code)
            => Assert.AreEqual(code,RoomClient.InviteCode(url));

        static string CheckpointReply(int revision,double time,int ack)
        {
            var world=new Match(new[] {new Player {id="other"}, new Player {id="guest"}}) {time=time};
            return $@"{{""id"":""guest"",""ack"":{ack},""rev"":{revision},""round"":7,
                ""room"":{{""code"":""ABC23"",""phase"":""play"",""host"":""other"",
                          ""players"":[{{""id"":""other""}},{{""id"":""guest""}}]}},
                ""sim"":""{Checkpoint.Encode(world)}"",""eventRows"":[]}}";
        }

        [Test]
        public void FinalDamageReplacesPredictionAndFollowsTheLocalSeat()
        {
            client.Join("ABC23","Guest",0,0);
            client.Update(0);
            response.Body=CheckpointReply(1,0,0);
            client.Update(.01);
            Assert.IsTrue(client.Predicting);
            client.Update(.16);

            MatchState result=null;
            client.Frame+=frame=>result=frame;
            response.Body=@"{""id"":""guest"",""rev"":2,""round"":7,
                ""room"":{""code"":""ABC23"",""phase"":""results"",""host"":""other"",
                        ""players"":[{""id"":""other""},{""id"":""guest""}]},
                ""frame"":{""winner"":{""id"":""other""},""hasDamageTotals"":true,
                         ""players"":[{""id"":""other"",""damageDealt"":120},
                                    {""id"":""guest"",""alive"":false,""damageDealt"":73.25}]}}";
            client.Update(.17);
            Assert.IsFalse(client.Predicting);
            Assert.IsTrue(result.hasDamageTotals);
            Assert.AreEqual(("guest",73.25),(result.players[0].id,result.players[0].damageDealt));
            Assert.AreEqual(("other",120d),(result.players[1].id,result.players[1].damageDealt));
            End(.18);
        }

        [Test]
        public void OverlappingPollsKeepNewestCheckpointAndDoNotDuplicateEvents()
        {
            int confirmed=0;
            int jumps=0;
            MatchState rendered=null;
            client.Confirmed+=m=>{ confirmed++; Assert.AreEqual("other",m.players[0].id); };
            client.Frame+=m=>{
                rendered=m;
                Assert.AreEqual("guest",m.players[0].id);
                jumps+=Array.FindAll(m.events,e=>e.kind=="jump").Length;
            };
            client.Join("ABC23","Guest",0,0);
            client.Update(0);
            response.Body=CheckpointReply(1,0,0);
            client.Update(.01);
            Assert.IsTrue(client.Predicting);
            client.Input(new MatchInput { jump=true });
            client.Update(.025);
            var older=response;
            older.Done=false;
            Assert.AreEqual(1,jumps);
            client.Update(.14);
            Assert.AreNotSame(older,response);
            response.Body=CheckpointReply(3,.13,1);
            client.Update(.15);
            older.Body=CheckpointReply(2,.05,0);
            older.Done=true;
            client.Update(.16);
            Assert.AreEqual(.13,rendered.time);
            Assert.AreEqual(2,confirmed);
            Assert.AreEqual(1,jumps);
            End(.17);
        }
    }
}
