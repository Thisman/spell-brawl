using System;
using System.Collections.Generic;
using static System.Math;
using static SpellBrawl.Maps;

namespace SpellBrawl
{
    // One deterministic simulation step is 1/30 s. No UnityEngine or wall-clock
    // dependency here. The parity suite replays the same inputs on the room server.
    public sealed partial class Match
    {
        public const double Tick = 1.0 / 30;
        public const double ResultsDelay = 3;
        public const double InitialRadius = 24;
        const double BaseHealth = 120, HeartBonus = 30;
        public readonly string map, mode;
        readonly Func<double> random;
        readonly SpellTuning tuning;
        // Unlike presentation events, this includes a bot's basic attack.
        public event Action<Player, string> CastAccepted;
        public uint? seed;
        public double time, radius = InitialRadius;
        public int serial;
        public bool preview;
        public Winner winner;
        // Live sessions opt in after publishing the deciding frame. Replays stop on that frame.
        public bool continueAfterWin;
        bool Finished => winner != null && !continueAfterWin;
        public readonly Player[] players;
        public readonly List<Shot> shots = new List<Shot>();
        public List<Zone> zones = new List<Zone>();
        List<Zone> nextZones = new List<Zone>();
        public readonly List<BattleEvent> events = new List<BattleEvent>();
        string actionSeq, sourceOrigin;
        int child, sourceOrdinal;
        bool returning;

        // Most projectiles and fields do not hit on a given tick. Capture the
        // pre-step ordinal, but only format a network key when it is needed.
        string Source => sourceOrigin == null ? null :
            sourceOrigin + "." + (returning ? "back" : sourceOrdinal.ToString());

        static double Limit(double x, double lo, double hi) => Min(hi, Max(lo, x));
        static double Clean(double x) => double.IsNaN(x) || double.IsInfinity(x) ? 0 : Limit(x, -100, 100);
        static double Gap(Point a, Point b) => Hypot(a.x - b.x, a.z - b.z);
        static (double, double) Direction(double x, double z)
        {
            double len = Hypot(x,z);
            return len < 1e-6 ? (0d, 0d) : (x/len, z/len);
        }

        // Round ties toward positive infinity, including negative values.
        static int Nearest(double n)
        {
            double floor = Floor(n);
            return (int)(n - floor >= .5 ? floor + 1 : floor);
        }
        static double Quantize(double n) => Nearest(n * 100) / 100d;

        // Draw the initial AI timers and subsequent decisions from a single
        // reproducible stream. Checkpoints already store the current cursor.
        public static Match CreateSeeded(Player[] players, uint seed, string mode = "ffa", string map = Default,
                                         SpellTuning tuning = null)
        {
            double Next() => Draw(ref seed);
            var match = new Match(players, mode, Next, map, tuning);
            match.seed = seed;
            return match;
        }

        static double Draw(ref uint cursor)
        {
            cursor = unchecked(cursor*1664525u + 1013904223u);
            return cursor / 4294967296d;
        }

        public Match(Player[] players, string mode = "ffa", Func<double> random = null, string map = Default,
                     SpellTuning tuning = null)
        {
            if (mode != "ffa") throw new ArgumentException("Only free-for-all matches are supported.", nameof(mode));
            this.mode = mode;
            this.map = map;
            this.random = random ?? new Random().NextDouble;
            this.tuning = tuning;
            this.players = new Player[players.Length];

            for (int i = 0; i < players.Length; ++i)
            {
                var row = players[i];
                var p = this.players[i] = new Player
                {
                    id = row.id, name = row.name, bot = row.bot, picks = row.picks
                };
                (p.outfit, p.skin) = OutfitCode.Resolve(row.outfit);
                p.hp = p.maxHp = BaseHealth + (p.Has("heart") ? HeartBonus : 0);
                if (map == "isles") (p.x,p.z) = IslandSpawn(i,players.Length);
                else
                {
                    double angle = 2*PI*i/players.Length;
                    p.x = Sin(angle)*17;
                    p.z = Cos(angle)*17;
                }
                (p.ax,p.az) = Direction(-p.x,-p.z);
                p.ai.think = this.random()*.42;
                p.ai.cast = 1.8 + this.random()*2.4;
                p.ai.ultimate = 18 + this.random()*15;
            }
        }

        public void Input(string id, MatchInput input)
        {
            var p = Array.Find(players, q => q.id == id);
            if (p == null || p.bot || !p.alive || Finished || input == null) return;
            Control(p, input);
        }

        public void Control(Player p, MatchInput input)
        {
            double x = Clean(input.x), z = Clean(input.z);
            double len = Max(1, Hypot(x,z));
            p.moveX = x/len;
            p.moveZ = z/len;
            var (dx,dz) = Direction(Clean(input.ax),Clean(input.az));
            if (dx != 0 || dz != 0) { p.ax = dx; p.az = dz; }
            p.lastInput = time;
            if (input.jump) { p.jump = true; p.jumpSeq = input.seq; }
            if (input.cast < 0 || input.cast > 4) return;
            double d = Clean(input.d);
            var aim = new MatchInput
            {
                cast = input.cast, seq = input.seq, ax = p.ax, az = p.az,
                d = Limit(d == 0 ? 14 : d, 1, 36)
            };
            for (int i = 0; i < p.casts.Count; ++i)
            {
                if (p.casts[i].cast != input.cast) continue;
                p.casts[i] = aim;
                return;
            }
            p.casts.Add(aim);
        }

        public void SetBot(string id, bool on)
        {
            var p = Array.Find(players, q => q.id == id);
            if (p == null) return;
            p.bot = on;
            p.casts.Clear();
            p.moveX = p.moveZ = 0;
            p.jump = false;
            p.ai.think = 0;
        }

        public void Remove(string id)
        {
            var p = Array.Find(players, q => q.id == id);
            if (p == null || !p.alive || winner != null) return;
            Kill(p, null);
            CheckWinner();
        }

        public void CheckWinner()
        {
            if (winner != null || preview) return;
            Player first = null;
            foreach (var p in players)
            {
                if (!p.alive) continue;
                if (first != null) return;
                first = p;
            }
            // Keep the canonical protocol values. Display labels are localised separately.
            if (first == null) winner = new Winner { name = "Ничья" };
            else winner = new Winner { id = first.id, name = first.name };
        }

        public void Step(double dt = Tick)
        {
            if (Finished || !(dt > 0)) return;
            time += dt;
            if (winner == null) radius = Limit(InitialRadius - Max(0,time-90)*.2,0,InitialRadius);
            // Equipment must resume before the first attacker acts, regardless of seat order.
            foreach (var p in players) ExpireSheep(p);
            foreach (var p in players)
            {
                if (!p.alive) continue;
                if (!Active(p,"shield")) p.shield = 0;
                for (int i = 0; i < 5; ++i) p.cd[i] = Max(0,p.cd[i]-dt);
                if (p.bot) Bot(p);
                foreach (var aim in p.casts)
                {
                    child = 0;
                    actionSeq = aim.seq != 0 ? aim.seq.ToString() : p.bot ? "b"+Nearest(time*30)+"-"+aim.cast : null;
                    Cast(p,aim.cast,aim);
                    actionSeq = null;
                }
                p.casts.Clear();
            }
            // A child (e.g. fire left by a meteor) first ticks on the next step.
            (zones,nextZones) = (nextZones,zones);
            returning = false;
            foreach (var zone in nextZones)
            {
                sourceOrigin = zone.origin ?? "z"+zone.id;
                sourceOrdinal = Nearest((zone.duration-zone.left)*30);
                if (AdvanceZone(zone,dt)) zones.Add(zone);
            }
            nextZones.Clear();

            int keep = 0;
            for (int i = 0; i < shots.Count; ++i)
            {
                var shot = shots[i];
                sourceOrigin = shot.origin ?? "s"+shot.id;
                returning = shot.returning;
                sourceOrdinal = shot.bounces;
                if (AdvanceShot(shot,dt)) shots[keep++] = shot;
            }
            shots.RemoveRange(keep,shots.Count-keep);
            sourceOrigin = null;
            foreach (var p in players) if (p.alive) Move(p,dt);
            CheckWinner();
        }

        // The authoritative room persists its last frame alongside the simulation
        // checkpoint. Count hits here, before the network trims event history.
        static double DamageDealt(string id, MatchState previous, BattleEvent[] hits)
        {
            double total = 0;
            if (previous != null)
                foreach (var player in previous.players)
                    if (player.id == id) { total = player.damageDealt; break; }
            foreach (var e in hits)
                if (e.kind == "hit" && !e.predicted && e.owner != null && e.owner == id)
                    total += e.applied;
            return total;
        }

        public MatchState Snapshot(MatchState previous = null)
        {
            var frame = new MatchState
            {
                // The arena keeps ticking until results. The round clock stops at the deciding tick.
                map = map, time = previous?.winner != null ? previous.time : Quantize(time), radius = Quantize(radius),
                hasDamageTotals = !preview && (previous == null || previous.hasDamageTotals),
                players = new PlayerState[players.Length], shots = new ShotState[shots.Count],
                zones = new ZoneState[zones.Count], events = events.ToArray(), winner = winner
            };
            events.Clear();
            for (int i = 0; i < players.Length; ++i)
            {
                var p = players[i];
                double? cold = Freeze(p);
                var state = frame.players[i] = new PlayerState
                {
                    id = p.id, name = p.name, skin = p.skin, outfit = p.outfit, bot = p.bot,
                    x = Quantize(p.x), y = Quantize(p.y), z = Quantize(p.z),
                    ax = Quantize(p.ax), az = Quantize(p.az), vx = Quantize(p.vx), vz = Quantize(p.vz),
                    hp = Ceiling(p.hp), maxHp = p.maxHp, alive = p.alive, picks = p.picks, kills = p.kills,
                    damageDealt = frame.hasDamageTotals ? DamageDealt(p.id,previous,frame.events) : 0,
                    healed = Quantize(p.healed), shield = Ceiling(p.shield), outside = p.outside,
                    haste = Active(p,"haste"), slow = Active(p,"slow"), phase = Protected(p),
                    ice = Active(p,"ice"), stun = Active(p,"stun"), silence = Active(p,"silence"),
                    root = Active(p,"root"), reflect = Active(p,"reflect"), rage = Active(p,"rage"),
                    boost = Active(p,"boost"), sanctuary = Active(p,"sanctuary"), veil = Active(p,"phase"),
                    frozen = cold.HasValue, freeze = cold ?? 0, poisoned = p.poison != null,
                    poisonAge = p.poison == null ? 0 : Max(0,1+time-p.poison.next),
                    disarmed = Active(p,"disarm"), sheep = Active(p,"sheep"), dance = Active(p,"dance")
                };
                state.hookOwner = HookOwner(p);
                if (state.hookOwner == null)
                    state.pulled = PullDirection(p,out state.pullX,out state.pullZ);
                else state.root = false; // Preserve any independent snare in the simulation.
                for (int j = 0; j < 5; ++j) state.cd[j] = Quantize(p.cd[j]);
            }
            for (int i = 0; i < shots.Count; ++i)
            {
                var s = shots[i];
                frame.shots[i] = new ShotState
                {
                    id = s.id, owner = s.owner.id, kind = s.kind, spell = s.spell, color = s.color, r = s.r,
                    x = Quantize(s.x), y = Quantize(s.y), z = Quantize(s.z), vx = Quantize(s.vx), vz = Quantize(s.vz)
                };
            }
            for (int i = 0; i < zones.Count; ++i)
            {
                var z = zones[i];
                Point at = z.kind == "anvil" ? z.target : (Point)z;
                frame.zones[i] = new ZoneState
                {
                    id = z.id, owner = z.owner.id, kind = z.kind, spell = z.spell, color = z.color, r = z.r,
                    x = Quantize(at.x), z = Quantize(at.z), left = Quantize(z.left), duration = z.duration,
                    target = z.target?.id, x2 = Quantize(z.x2), z2 = Quantize(z.z2)
                };
            }
            return frame;
        }
    }
}
