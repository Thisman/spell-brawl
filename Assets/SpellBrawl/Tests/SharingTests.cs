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
            header.Contains("5 на 5") && header.Contains("og:url\" content=\""+origin+"\""),"Russian sharing defaults");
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
            invite.Contains("Войти в M2XP9") && invite.Contains(picture),"normalized invite link");
        string en=Share.Markup(origin,"m2xp9","en");
        Assert.IsTrue(en.Contains("en_US") && en.Contains("Join M2XP9") &&
            en.Contains(origin+"?room=M2XP9&amp;lang=en"),"English invite link");
        Assert.IsTrue(Share.Markup(origin,null,"en").Contains("Spell Brawl · Mage Arena") &&
            Share.Markup(origin,null,"unknown")==plain,"language fallback");
        foreach (var code in new[]{"","BAD","A01BC","ABCDEF","\"><b>oops</b>","AB&CD"})
            Assert.IsTrue(Share.Markup(origin,code,null)==plain,"invalid invite ignored");
    }

    }
}
