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

    // One ordered roster for saved appearances, the UI and the imported prefabs.
    // Hero numbers are one-based. The first entry is also the fallback for old saves.
    // As with Cards, these lookup tables are constant across matches. The simulation
    // assembly also runs outside Unity, without its lifecycle attributes.
#pragma warning disable UAL0010, UAL0013
    public static class OutfitCode
    {
        public const int Count = 26;
        static readonly (int outfit, int palette, string key, string ru, string en)[] heroes =
            new (int, int, string, string, string)[Count]
        {
            (170, 3, "Lotti", "Лотти", "Lotti"),
            (220, 2, "Cannoli", "Шеф Канноли", "Chef Cannoli"),
            (131, 0, "Grimhay", "Пугало", "Grimhay"),
            (132, 5, "Pixelia", "Пикселия", "Pixelia"),
            (133, 0, "Morrow", "Морроу", "Istra Morrow of Cistern"),
            (134, 1, "Pebble", "Пеббл", "Istra Pebble of Switchyard"),
            (135, 2, "Otto", "Отто", "Tea-Kettle Otto"),
            (136, 3, "Pippik", "Пиппик", "Pippik Azoth"),
            (137, 4, "Vulkrel", "Вулкрел", "Vulkrel Skull-Anvil"),
            (138, 5, "Kiki", "Кики", "Kiki Taniguchi"),
            (139, 0, "Crankbox", "Кранкбокс", "Crankbox Junior"),
            (140, 1, "Cedric", "Седрик", "Cedric Boxwood"),
            (141, 2, "Nora", "Нора", "Nora Emberhearth"),
            (142, 3, "Haruto", "Харуто", "Haruto Kawanishi"),
            (143, 4, "Kheper", "Хепер-Сет", "Kheper-Set Dunewarden"),
            (145, 0, "Orin", "Орин", "Orin Tschudi"),
            (146, 1, "Pietro", "Пьетро", "Pietro Salto"),
            (147, 2, "Grubba", "Грабба", "Grubba Helt"),
            (148, 3, "Tovan", "Тован", "Tovan Flint of Glasshouse"),
            (149, 4, "Hamish", "Хэмиш", "Hamish MacAllister"),
            (150, 5, "Mirell", "Мирелл", "Mirell Durnak"),
            (151, 0, "Buzzy", "Баззи", "Buzzy Cathode"),
            (152, 1, "Pippa", "Пиппа", "Pippa Turnstile"),
            (153, 2, "Gaspard", "Гаспар", "Gaspard Valais"),
            (154, 3, "Chamomile", "Ромашка", "Chamomile Teaspout"),
            (155, 4, "Mochi", "Моти", "Mochi Sakurazaka")
        };

        // Resolve exact presets first. Only the top quarter of legacy outfit
        // bytes maps to Cannoli. Removed codes and invalid values open Lotti.
        static readonly int[] byCode = IndexPresets();
        static int[] IndexPresets()
        {
            var index = new int[byte.MaxValue+1];
            for (int i=0; i<Count; i++) index[heroes[i].outfit] = i+1;
            return index;
        }

        public static int Character(int outfit)
        {
            if (outfit < 0 || outfit > byte.MaxValue) return 1;
            if (byCode[outfit] != 0) return byCode[outfit];
            return outfit >= 192 ? 2 : 1;
        }

        public static (int outfit, int palette, string key, string ru, string en) Hero(int character) =>
            heroes[character >= 1 && character <= Count ? character-1 : 0];

        public static int ForCharacter(int character) => Hero(character).outfit;
        public static (int outfit, int palette) Resolve(int outfit)
        {
            var hero = Hero(Character(outfit));
            return (hero.outfit,hero.palette);
        }
        public static int Normalize(int outfit) => Resolve(outfit).outfit;
        public static int Palette(int outfit) => Resolve(outfit).palette;
        public static int ForBot(int seat) => ForCharacter(1 + seat % Count);
    }
#pragma warning restore UAL0010, UAL0013

    [Serializable]
    public class Fighter : Point
    {
        public string id, name;
        public int skin, outfit, kills;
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
        // Hook timers live in the regular checkpointed buff map. The owner's
        // key is independent of the last hit, which another attacker can replace.
        string hookKey;
        internal string HookKey => hookKey ??= "hook:" + id;
        public readonly Ai ai = new Ai();
        public readonly Dictionary<string, double> buffs = new Dictionary<string, double>();
        // Preserve insertion order on repeated casts of the same slot.
        public readonly List<MatchInput> casts = new List<MatchInput>(5);
        // Keep the draft intact. Match removes the sheep key before any cast on expiry.
        public bool Has(string id) => !buffs.ContainsKey("sheep") && Array.IndexOf(picks, id) >= 0;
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
        public double damageDealt;
        public bool haste, slow, phase, ice, stun, silence, root, reflect, rage;
        public bool boost, sanctuary, veil, frozen, poisoned, disarmed, pulled, sheep, dance;
        public string hookOwner;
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
    }

    [Serializable]
    public sealed class MatchState
    {
        public string map;
        public double time, radius;
        public bool hasDamageTotals;
        public PlayerState[] players;
        public ShotState[] shots;
        public ZoneState[] zones;
        public BattleEvent[] events;
        public Winner winner;
    }
}
