using NUnit.Framework;

namespace SpellBrawl.Tests
{
    public sealed class RelayRouteTests
    {
        [Test]
        public void NativeRoomProfileLoadsAndSpecifiesAUsableRoute()
        {
            var settings=RoomNetworkSettings.Current;
            Assert.IsNotNull(settings);
            Assert.IsTrue(settings.UsesRelay || !string.IsNullOrEmpty(settings.Endpoint));
        }

        [TestCase("https://play.example.org","https://play.example.org/api")]
        [TestCase("https://play.example.org:2443/api","https://play.example.org:2443/api")]
        [TestCase("http://play.example.org","")]
        [TestCase("https://play.example.org/home","")]
        [TestCase("https://name@play.example.org","")]
        [TestCase("https://play.example.org/?room=ABCDE","")]
        public void NativeDedicatedSettingsOnlyAcceptTheServerOrigin(string address,string expected) =>
            Assert.AreEqual(expected,RoomNetworkSettings.Api(address));

        [TestCase("https://html-classic.itch.zone/html/42/index.html",true)]
        [TestCase("https://game.itch.io/brawl",true)]
        [TestCase("https://html.itch.ovh/game/index.html",true)]
        [TestCase("https://spell-brawl.arcane-orbit-5779.chatgpt.site/",true)]
        [TestCase("https://chatgpt.site.example/",false)]
        [TestCase("http://127.0.0.1:4174/?network=relay",true)]
        [TestCase("https://myitch.io/brawl",false)]
        [TestCase("https://itch.zone.example/game",false)]
        [TestCase("http://127.0.0.1:4174/",false)]
        [TestCase("",false)]
        public void SelectsBackend(string address,bool relay) => Assert.AreEqual(relay,RelayPlay.ForPage(address));

        [TestCase("ABC123","ABC123")]
        [TestCase("aZ0123456789","AZ0123456789")]
        [TestCase("ABCDE","")]
        [TestCase("ABC1234567890","")]
        [TestCase("ABC%2F12","")]
        public void ValidatesRelayInvites(string input,string output) =>
            Assert.AreEqual(output,RoomClient.InviteCode("https://html.itch.zone/123/index.html?room="+input));

        [Test]
        public void LinkRetainsOnlyGameLocationAndRoom()
        {
            const string address="http://127.0.0.1:4174/subdir/index.html?seat=host&network=relay&testing=1#test";
            string url=RelayPlay.Invite(address,"1ABC24");
            Assert.AreEqual("http://127.0.0.1:4174/subdir/index.html?network=relay&room=1ABC24",url);
            Assert.AreEqual("1ABC24",RoomClient.InviteCode(url));
            Assert.IsEmpty(RoomClient.InviteCode("http://127.0.0.1:4174/?room=1ABC24"));
        }
    }
}
