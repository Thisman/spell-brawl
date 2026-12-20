#if UNITY_EDITOR || !UNITY_WEBGL
using System;
using System.Net;
using System.Text.RegularExpressions;

namespace SpellBrawl.Server
{

public static class Share
{
    public static bool Code(string value) => value != null && Regex.IsMatch(value,@"\A[A-Z2-9]{5}\z");
    public static string Inject(string html,string tags)
    {
        const string marker="<!-- share-meta -->";
        if (html.Contains(marker)) return html.Replace(marker,tags);
        int start=html.IndexOf("<head>",StringComparison.OrdinalIgnoreCase);
        return start<0 ? html : html.Insert(start+6,tags);
    }
    public static string Markup(string origin,string code,string language)
    {
        bool en=language=="en";
        code=code?.Trim().ToUpperInvariant();
        bool invite=Code(code);
        var root=WebUtility.HtmlEncode(origin.TrimEnd('/'))+"/";
        string canonical=root+(invite ? "?room="+code : "")+(en ? (invite ? "&amp;" : "?")+"lang=en" : "");
        string image=root+"spell-brawl-duel.jpg";
        string title=invite
            ? en ? $"Spell Brawl · Invitation to room {code}" : $"Spell Brawl · Приглашение в комнату {code}"
            : en ? "Spell Brawl · Mage Arena" : "Spell Brawl · Арена магов";
        string desc=invite
            ? en ? $"You’re invited to the arena! Open this link on a computer or tablet and select “Join {code}”."
                 : $"Тебя зовут на арену! Открой ссылку на компьютере или планшете и нажми «Войти в {code}»."
            : en ? "Pick your spells and knock your friends into lava. Play free-for-all or 5v5 with up to 10 players in your browser."
                 : "Выбирай заклинания и сталкивай друзей в лаву. До 10 игроков в браузере. Каждый за себя или 5 на 5.";
        string alt=en ? "Two mages clash on floating islands beneath the Spell Brawl logo"
                      : "Два мага скрестили заклинания на парящих островах под логотипом Spell Brawl";
        return string.Join("\n", new []
        {
            $@"<meta name=""description"" content=""{desc}"">",
            $@"<link rel=""canonical"" href=""{canonical}"">",
            $@"<meta property=""og:type"" content=""website"">",
            $@"<meta property=""og:locale"" content=""{(en ? "en_US" : "ru_RU")}"">",
            $@"<meta property=""og:site_name"" content=""Spell Brawl"">",
            $@"<meta property=""og:title"" content=""{title}"">",
            $@"<meta property=""og:description"" content=""{desc}"">",
            $@"<meta property=""og:url"" content=""{canonical}"">",
            $@"<meta property=""og:image"" content=""{image}"">",
            $@"<meta property=""og:image:type"" content=""image/jpeg"">",
            $@"<meta property=""og:image:width"" content=""1200"">",
            $@"<meta property=""og:image:height"" content=""630"">",
            $@"<meta property=""og:image:alt"" content=""{alt}"">",
            $@"<link rel=""image_src"" href=""{image}"">",
            $@"<meta name=""twitter:card"" content=""summary_large_image"">",
            $@"<meta name=""twitter:title"" content=""{title}"">",
            $@"<meta name=""twitter:description"" content=""{desc}"">",
            $@"<meta name=""twitter:image"" content=""{image}"">",
            $@"<meta name=""twitter:image:alt"" content=""{alt}"">",
        });
    }
}
}
#endif
