using System;
using System.Collections.Generic;

namespace SpellBrawl
{
    // Match state is independent of the Unity frame rate, physics engine and renderers.
    // Only the *State objects, Winner and BattleEvent cross the snapshot boundary.
    [Serializable]
    public class Point
    {
        public double x, y, z;
        public Point() {}
        public Point(double x, double z, double y = 0)
        {
            this.x = x;
            this.z = z;
            this.y = y;
        }
    }

    [Serializable]
    public sealed class MatchInput
    {
        public double x, z, ax, az, d;
        public bool jump;
        public int cast = -1, seq;
    }

    [Serializable]
    public class Fighter : Point
    {
        public string id, name;
        public int skin, outfit, team, kills;
        public bool alive = true, bot, outside;
        public string[] picks = Array.Empty<string>();
        public double hp, maxHp, ax, az, vx, vz, healed, shield;
        public double[] cd = new double[5];
    }

    public sealed class Player : Fighter
    {
        public double vy, walkX, walkZ, pushX, pushZ, moveX, moveZ, lastInput, lastDamage;
        public double nextTrail, trailX, trailZ, exposure, creditUntil;
        public int shotCount, jumpSeq, jumped, lavaOrdinal, dotOrdinal, hitOrdinal;
        public bool jump, usedPotion;
        public string leap, creditSpell;
        public Player lastHit;
        public Poison poison;
        public readonly Ai ai = new Ai();
        public readonly Dictionary<string, double> buffs = new Dictionary<string, double>();
        // Preserve insertion order on repeated casts of the same slot.
        public readonly List<MatchInput> casts = new List<MatchInput>(5);
        public bool Has(string id) => Array.IndexOf(picks, id) >= 0;
    }

    public sealed class Poison
    {
        public Player owner;
        public int left;
        public double next;
    }

    public sealed class Ai
    {
        public double think, cast, ultimate;
        public int turn;
    }

    public sealed class Shot : Point
    {
        public int id, bounces;
        public Player owner;
        public string kind, spell, color, origin;
        public double vx, vz, speed, r, damage, force, left;
        public bool returning;
        public readonly Dictionary<Player, double> hits = new Dictionary<Player, double>();
    }

    public sealed class Zone : Point
    {
        public int id;
        public Player owner, target;
        public string kind, spell, color, origin;
        public double x2, z2, r, duration, left, next;
        public HashSet<Player> inside;
        // Each overlapping ice field has its own countdown in Player.buffs.
        string chillKey;
        internal string ChillKey => chillKey ??= "chill:" + id;
    }

    [Serializable]
    public sealed class PlayerState : Fighter
    {
        public bool haste, slow, phase, ice, stun, silence, root, reflect, rage;
        public bool boost, sanctuary, veil, frozen, poisoned, disarmed, pulled;
        public double freeze, pullX, pullZ, poisonAge;
        public double vy, pushX, pushZ; // Present on extrapolated frames only.
    }

    [Serializable]
    public sealed class ShotState : Point
    {
        public int id;
        public string owner, kind, spell, color;
        public double vx, vz, r;
    }

    [Serializable]
    public sealed class ZoneState : Point
    {
        public int id;
        public string owner, target, kind, spell, color;
        public double r, left, duration, x2, z2;
    }

    [Serializable]
    public sealed class BattleEvent : Point
    {
        public string kind, color, owner, target, spell, strike, seq;
        public double x2, y2, z2, r, amount, damage, applied, blocked;
        public bool push, seen, predicted;
    }

    [Serializable]
    public sealed class Winner
    {
        public string id, name;
        public int team;
    }

    [Serializable]
    public sealed class MatchState
    {
        public string map;
        public double time, radius;
        public PlayerState[] players;
        public ShotState[] shots;
        public ZoneState[] zones;
        public BattleEvent[] events;
        public Winner winner;
    }
}
