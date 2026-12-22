using System;
using System.Collections.Generic;

namespace SpellBrawl
{
    public static class DraftRules
    {
        public const int PickCount = 7;

        // The basic attack is always available, never offered. The first three
        // slots hold spells, the fourth an ultimate, and the final three items.
        public static string[] Offer(IList<string> picks, Random random)
        {
            int n = picks.Count;
            if (n >= PickCount) return Array.Empty<string>();
            int first = n < 3 ? 1 : n == 3 ? Cards.UltimateStart : Cards.ItemStart;
            int end = n < 3 ? Cards.UltimateStart : n == 3 ? Cards.ItemStart : Cards.All.Length;
            var pool = new List<string>(end - first);
            for (int i = first; i < end; i++)
                if (!picks.Contains(Cards.All[i].id)) pool.Add(Cards.All[i].id);
            var choices = new string[3];
            for (int i = 0; i < choices.Length; ++i)
            {
                int index = random.Next(pool.Count);
                choices[i] = pool[index];
                pool.RemoveAt(index);
            }
            return choices;
        }

        public static string[] BotLoadout(Random random)
        {
            var picks = new List<string>(PickCount);
            while (picks.Count < PickCount) picks.Add(Offer(picks, random)[0]);
            return picks.ToArray();
        }
    }
}
