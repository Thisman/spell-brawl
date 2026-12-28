using NUnit.Framework;
using System.IO;
using SpellBrawl.Server;

namespace SpellBrawl.Tests
{
    public sealed class SharingTests
    {
        [Test]
        public void CardsKeepOnlyValidatedRoomAndLanguage()
    {
        const string origin="https://game.example/";
        string plain=Share.Markup(origin,null,null);
        string header=Share.Inject("<head><!-- share-meta --></head>",plain);
        Assert.IsTrue(header.StartsWith("<head><meta") && header.Contains("Spell Brawl · Арена магов") &&
            header.Contains("Каждый за себя") && header.Contains("og:url\" content=\""+origin+"\""),"Russian sharing defaults");
        StringAssert.DoesNotContain("5 на 5",header);
        Assert.IsTrue(header.Contains("og:image:type\" content=\"image/jpeg") &&
            header.Contains("og:image:width\" content=\"1200") && header.Contains("og:image:height\" content=\"630"),
            "preview dimensions and MIME");
        string picture=origin+"spell-brawl-duel.jpg";
        Assert.IsTrue(header.Contains("og:image\" content=\""+picture) &&
            header.Contains("twitter:image\" content=\""+picture),"public preview image");
        byte[] jpg=File.ReadAllBytes(Path.Combine("Assets/SpellBrawl/Editor","spell-brawl-duel.jpg"));
        Assert.IsTrue(jpg[0]==255 && jpg[1]==216 && jpg[^2]==255 && jpg[^1]==217,"published JPEG");
        string invite=Share.Markup(origin," m2xp9 ",null);
        Assert.IsTrue(invite.Contains("rel=\"canonical\" href=\""+origin+"?room=M2XP9\"") &&
            invite.Contains("автоматически войти в комнату M2XP9") && invite.Contains(picture),"normalized invite link");
        string en=Share.Markup(origin,"m2xp9","en");
        Assert.IsTrue(en.Contains("en_US") && en.Contains("join room M2XP9 automatically") &&
            en.Contains(origin+"?room=M2XP9&amp;lang=en"),"English invite link");
        string english=Share.Markup(origin,null,"en");
        Assert.IsTrue(english.Contains("Spell Brawl · Mage Arena") && english.Contains("free-for-all") &&
            Share.Markup(origin,null,"unknown")==plain,"language fallback");
        StringAssert.DoesNotContain("5v5",english);
        foreach (var code in new[]{"","BAD","A01BC","ABCDEF","\"><b>oops</b>","AB&CD"})
            Assert.IsTrue(Share.Markup(origin,code,null)==plain,"invalid invite ignored");
    }

    }
}
