using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace SpellBrawl.Server
{
    // No names, identifiers, credentials or other free text may be persisted.
#if UNITY_6000_7_OR_NEWER
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
#endif
    static class Statistics
    {
        static readonly HashSet<string> CardsById = new HashSet<string>(Cards.All.Select(c=>c.id));
        static readonly HashSet<string> Goals = new HashSet<string> { "sb_room","sb_pick","sb_round_start","sb_pvp","sb_exit","sb_round_end","sb_win","sb_reconnect" };
        static readonly HashSet<string> Numbers = new HashSet<string> { "version","humans","bots","step","seconds","duration","survival","outside","place","kills","deaths",
            "damage","taken","lava","healing","pushes","jumps","casts","hits","fps","ping","p95","jitter","directPing","directP95","directPct","samples","directSamples" };
        static readonly HashSet<string> Tags = new HashSet<string> { "arena","isles","ruins","left","win","loss","draw","draft","countdown","play","results","lobby","host","guest" };
        public static bool Valid(JToken item,int depth=0)
        {
            if (item is not JObject obj || depth>2) return false;
            foreach (var p in obj.Properties())
            {
                var v=p.Value;
                if (Numbers.Contains(p.Name))
                {
                    if (item.Number(p.Name,-1) is <0 or >1e7) return false;
                    continue;
                }
                switch (p.Name)
                {
                    case "goal": if (!Goals.Contains(item.Str(p.Name))) return false; break;
                    case "mode": if (item.Str(p.Name)!="ffa") return false; break;
                    case "map": case "phase": case "outcome": case "role":
                        if (!Tags.Contains(item.Str(p.Name))) return false;
                        break;
                    case "solo": if (v.Type!=JTokenType.Boolean) return false; break;
                    case "card": if (!CardsById.Contains(item.Str(p.Name))) return false; break;
                    case "picks": case "offers":
                        if (v is not JArray list || list.Count>21 ||
                            list.Any(x=>x.Type!=JTokenType.String || !CardsById.Contains((string)x))) return false;
                        break;
                    case "skills":
                        if (v is not JArray skills || skills.Count>43 || skills.Any(x=>!Valid(x,depth+1))) return false;
                        break;
                    default: return false;
                }
            }
            return depth>0 || item.Str("goal")!=null;
        }
    }
}
