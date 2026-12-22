using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace SpellBrawl
{
    // Keep the dashboard's Russian labels regardless of the player's language.
    // Only catalogue names, fixed tags and counters enter the browser bridge.
    internal static class MetricaReport
    {
        static Card[] Known(IEnumerable<string> ids,int limit) =>
            (ids ?? Array.Empty<string>()).Take(limit).Where(RoundMetrics.Card).Select(Cards.Get).ToArray();

        static double Tenth(double n) => n>=0 && n<=1e7 ? Math.Floor(n*10+.5)/10 : 0;

        internal static void Pick(DraftChoice choice,Action<string,JObject> send)
        {
            if (choice==null || choice.step<1 || choice.step>7 || !RoundMetrics.Card(choice.card)) return;
            var offers=Known(choice.offers,3);
            if (offers.Length==0) return;
            send("sb_pick",new JObject { ["Выбор карты"]=new JObject {
                ["Шаг"]=choice.step, ["Карта"]=Cards.Get(choice.card).nameRu,
                ["Секунд"]=Math.Min(20,Tenth(choice.seconds)),
                ["Варианты"]=string.Join(" · ",offers.Select(c=>c.nameRu))
            }});
        }

        internal static void Round(RoundReport report,bool played,string version,Action<string,JObject> send)
        {
            if (report==null) return;
            if (report.goal=="sb_win")
            {
                // FinishReport has already emitted the complete sb_round_end.
                send("sb_win",null);
                return;
            }
            string mode=report.mode=="teams" ? "5 на 5" : "Каждый за себя";
            if (report.goal=="sb_round_start")
            {
                var match=new JObject {
                    ["Карта"]=report.map=="ruins" ? "Руины" : report.map=="isles" ? "Острова" : "Арена",
                    ["Режим"]=mode, ["Игра"]=report.solo ? "Соло" : report.humans>1 ? "С друзьями" : "Комната с ботами",
                    ["Людей"]=report.humans, ["Ботов"]=report.bots
                };
                if (!string.IsNullOrEmpty(version) && version.Length<=64 && version.All(c=>c=='.' || c>='0' && c<='9'))
                    match["Версия"]=version;
                send("sb_round_start",new JObject { ["Матч"]=match });
            }
            else if (report.goal=="sb_round_end" || report.goal=="sb_exit")
            {
                string result=report.outcome switch {
                    "win"=>"Победа", "loss"=>"Поражение", "draw"=>"Ничья", "left"=>"Выход", _=>null
                };
                if (result==null) return;
                send(report.goal,new JObject { ["Итог"]=new JObject {
                    ["Исход"]=result, ["Этап"]=played ? "Бой" : "Выбор карт", ["Режим"]=mode
                }});
                if (played)
                {
                    Battle(report,send);
                    return;
                }
            }
            else return;

            // Count offers at round start, or on leaving an unfinished draft.
            Counts(Known(report.offers,21),"Выпало","Выпало предметов",1,send);
            Counts(Known(report.picks,7),"Выбрано","Выбрано предметов",1,send);
        }

        static void Counts(Card[] cards,string spells,string items,int value,Action<string,JObject> send)
        {
            var active=new JObject();
            var gear=new JObject();
            foreach (var card in cards)
            {
                var rows=Cards.IndexOf(card.id)<Cards.ItemStart ? active : gear;
                rows[card.nameRu]=((int?)rows[card.nameRu] ?? 0)+value;
            }
            Group(spells,active,send);
            Group(items,gear,send);
        }

        static void Battle(RoundReport r,Action<string,JObject> send)
        {
            var quality=new JObject();
            if (r.fps>0) quality["FPS"]=r.fps;
            if (!r.solo && r.samples>0)
            {
                quality["Сервер, мс"]=r.ping;
                quality["P95 сервера"]=r.p95;
                quality["Колебания, мс"]=r.jitter;
            }
            if (!r.solo && r.directSamples>0)
            {
                quality["Напрямую, мс"]=r.directPing;
                quality["P95 напрямую"]=r.directP95;
            }
            if (!r.solo && r.humans>1) quality["Прямые связи, %"]=r.directPct;
            Group("Соединение",quality,send);
            Group("Бой",new JObject {
                ["Место"]=r.place, ["Секунд"]=Tenth(r.duration), ["Выживание"]=Tenth(r.survival),
                ["За кругом"]=Tenth(r.outside), ["Выбито"]=r.kills, ["Смертей"]=r.deaths,
                ["Урон"]=Tenth(r.damage), ["Получено"]=Tenth(r.taken), ["Лава"]=Tenth(r.lava),
                ["Лечение"]=Tenth(r.healing), ["Отбрасываний"]=r.pushes, ["Прыжки"]=r.jumps
            },send);

            void BySkill(string label,Func<SkillTotals,JToken> value)
            {
                if (r.skills==null) return;
                var rows=new JObject();
                foreach (var s in r.skills.Take(Cards.ItemStart))
                    if (s!=null && RoundMetrics.Card(s.card) && Cards.IndexOf(s.card)<Cards.ItemStart)
                        rows[Cards.Get(s.card).nameRu]=value(s);
                Group(label,rows,send);
            }
            BySkill("Применения",s=>s.casts);
            BySkill("Попадания",s=>s.hits);
            BySkill("Урон способностей",s=>Tenth(s.damage));
            BySkill("Убийства способностями",s=>s.kills);
            BySkill("Отбрасывания",s=>s.pushes);

            if (r.outcome=="left") return;
            // Zeroes from losses and draws belong in the win-rate denominator.
            int win=r.outcome=="win" ? 100 : 0;
            var picks=Known(r.picks,7);
            Counts(picks,"Победы с картой, %","Победы с предметом, %",win,send);
            if (picks.Length==0) return;
            var names=picks.Select(c=>c.nameRu).OrderBy(name=>name,StringComparer.Ordinal);
            Group("Победы со сборкой, %",new JObject { [string.Join(" · ",names)]=win },send);
        }

        // Split large sets of Cyrillic keys at row boundaries, after counting
        // duplicates. Each card contributes just one sample per group.
        static void Group(string label,JObject rows,Action<string,JObject> send)
        {
            if (!rows.HasValues) return;
            var packet=new JObject { [label]=rows };
            if (Uri.EscapeDataString(packet.ToString(Formatting.None)).Length<=1500)
            {
                send(null,packet);
                return;
            }
            if (rows.Count==1) return;
            int half=rows.Count/2;
            Group(label,new JObject(rows.Properties().Take(half)),send);
            Group(label,new JObject(rows.Properties().Skip(half)),send);
        }
    }
}
