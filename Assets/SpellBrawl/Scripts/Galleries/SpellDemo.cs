#if UNITY_EDITOR
using System;

namespace SpellBrawl
{
    // Stage real inputs, not canned particle animations. Everything including
    // targeting, durations, collisions and projectiles runs through Match.Step.
    public sealed class SpellDemo
    {
        public readonly Match match;
        public readonly int index;
        public readonly double length;
        public int Steps { get; private set; }
        readonly string id;
        readonly int cast;
        public SpellDemo(int index, int skin = 0, int outfit = 0)
        {
            this.index = index;
            id = Cards.All[index].id;
            cast = index == 0 ? 0 : index < Cards.UltimateStart ? 1 : index < Cards.ItemStart ? 4 : -1;
            var picks = new[] { "fireball", "leap", "trail", "meteor" };
            if (cast > 0) picks[cast - 1] = id;
            if (cast < 0) { Array.Resize(ref picks, 5); picks[4] = id; }
            var players = new Player[4];
            for (int i = 0; i < players.Length; ++i)
            {
                int code = i == 0 ? outfit : OutfitCode.ForBot(i);
                players[i] = new Player { id = "p" + i,
                    skin = i == 0 ? skin : OutfitCode.Palette(code), outfit = code,
                    picks = i == 0 ? picks : new[] { "ray", "fireball", "hook", "solar" } };
            }
            if (id == "blizzard") players[2].picks[0] = "blink";
            match = new Match(players, random: () => .375);
            if (id == "cloak") match.time = 194; // The shrinking rim starts just inside the caster.
            Place(0, 0, 4);
            Place(1, 0, id == "mine" ? -5 : -1.5);
            Place(2, 2.6, -2.6);
            Place(3, id == "hook" ? -5 : -2.6, -2.6);
            if (id == "slap") Place(1,0,1.8);
            if (id == "tempest")
            {
                Place(1,0,0);
                Place(2,3,2);
                Place(3,-3,2);
            }
            if (id == "veil")
            {
                // Line the caster up between the attacker and a second target.
                Place(0,0,0);
                Place(1,5,0);
                Place(2,-5,0);
                Place(3,0,-5);
            }
            if (id == "heal" || id == "rewind" || id == "fang" || id == "potion" || id == "moss")
                match.players[0].hp = id == "potion" ? 36 : 58;
            length = id switch
            {
                "bolt" or "dash" or "blink" or "swap" or "ray" or "chain" or "fireball" or "scatter" or "plume" => 2.5,
                "leap" or "recoil" or "hook" or "repulse" or "rock" or "solar" or "mine" or "shuffle" or "veil" => 3,
                // Leave time after the meteor fire to inspect the burned soil.
                "ice" or "blizzard" or "meteor" => 10,
                "ricochet" => 7,
                "slap" => 3,
                "sheep" or "anvil" => 4.5,
                "dance" => 5.5,
                "juggernaut" => 9,
                "moss" => 12,
                "trail" or "portal" => 8,
                _ => index >= Cards.UltimateStart ? 8 : 6
            };
        }
        void Place(int seat, double x, double z)
        {
            var p = match.players[seat];
            p.x = x; p.z = z;
            p.ax = 0; p.az = seat == 0 ? -1 : 1;
        }
        public void Step()
        {
            int step = Steps++;
            // Keep the caster inside the initial camera view and leave room for
            // the return jump, fire trail and delayed mine to actually trigger.
            int walk = step - 13;
            double x = 0, z = 0;
            if (id == "rewind" && walk >= 0 && walk < 16) x = 1;
            if (id == "trail")
            {
                if (walk >= 0 && walk < 26) z = -1;
                if (walk >= 26 && walk < 40) x = 1;
            }
            if (id is "rush" or "boots" or "plume" or "portal")
            {
                int span = id == "rush" ? 12 : 16;
                if (walk >= 0 && walk < span * 2) x = walk < span ? 1 : -1;
            }
            int slot = step == 10 ? cast : -1;
            bool jump = (id == "feather" && (step == 10 || step == 26)) || id == "plume" && step == 10;
            // Keep the one-second Comet Tail trail clear of incoming fire.
            bool itemDuel = cast < 0 && id != "plume";
            if (id == "juggernaut" && step >= 16 && match.Active(match.players[0],"rage") ||
                itemDuel && step > 10) slot = 0;
            if (id == "watch" && step >= 10) slot = match.players[0].cd[1] <= Match.Tick ? 1 : -1;
            double distance = id == "heal" || id == "sanctuary" ? 1 : id == "watch" ? match.players[0].z - match.players[1].z : 5.5;
            match.Input("p0", new MatchInput { ax=0, az=-1, d=distance, cast=slot, jump=jump, x=x, z=z });
            // Fireball explodes at the aimed point even when it hits nothing.
            // Aim beyond the ghost so both shots visibly pass through its body.
            if (id == "veil" && (step == 20 || step == 40))
                match.Input("p1",new MatchInput { ax=-1, d=15, cast=step == 20 ? 2 : 0 });
            bool counter = id == "mirror" || id == "aegis" || id == "sanctuary" || itemDuel;
            if (counter && step == 20) match.Input("p1", new MatchInput { az=1, d=5.5, cast=2 });
            if (id == "mine" && step == 42) match.Input("p1", new MatchInput { az=1, z=1 });
            if (id is "anvil" or "sheep")
            {
                // Show the target moving under the anvil, then resuming after the stun.
                int direction = step < 26 || step >= 64 ? 1 : -1;
                match.Input("p1",new MatchInput { az=1, x=step>=13 && step<118 ? direction*.55 : 0 });
            }
            if (id is "ice" or "frost" or "rootfield" or "tether")
                match.Input("p1", new MatchInput { az=1, x=step >= 24 && step < 44 ? 1 : 0, z=id == "tether" && step < 65 ? -1 : 0 });
            if (id == "blizzard")
            {
                // Keep moving through the freeze, then run back as the field melts.
                // A second mage can still cast Blink while completely frozen.
                int direction = step < 260 ? 1 : -1;
                match.Input("p1", new MatchInput { az=1, x=.4*direction, z=.35*direction });
                if (step == 95) match.Input("p2", new MatchInput { ax=-.3, az=-1, d=11, cast=1 });
                if (step >= 100) match.Input("p2", new MatchInput { ax=-1, x=step < 118 ? -1 : 0 });
            }
            match.Step(Match.Tick);
        }
    }
}
#endif
