using System;
using System.Collections.Generic;

namespace SpellBrawl
{
    public sealed partial class Match
    {
        const double FreezeTime = 2;

        // Only the HP above the normal cap is unavailable. Keep that amount in
        // the checkpointed effect map so refreshing the same spell never heals.
        static void SuppressItems(Player p)
        {
            p.buffs.Remove("boost");
            if (!p.Has("heart")) return;
            p.buffs["sheep:hp"] = Math.Max(0,p.hp-BaseHealth);
            p.maxHp = BaseHealth;
            p.hp = Math.Min(p.hp,p.maxHp);
        }

        void ExpireSheep(Player p)
        {
            if (!p.buffs.TryGetValue("sheep",out double until) || until > time+1e-6) return;
            p.buffs.Remove("sheep");
            if (!p.buffs.TryGetValue("sheep:hp",out double reserve)) return;
            p.buffs.Remove("sheep:hp");
            p.maxHp = BaseHealth + HeartBonus;
            if (p.alive) p.hp += reserve;
        }

        // During AdvanceZone the output list is only partially built. In particular,
        // a healing pulse must see ice fields processed later in this same tick.
        List<Zone> EffectZones => nextZones.Count == 0 ? zones : nextZones;

        bool InBlizzard(Zone z, Player p) => z.left > 1e-6 && p.alive &&
            z.owner != p && !Protected(p) && Gap(p,z) <= z.r;

        // Keep the time of full freeze in the existing checkpointed buff timers.
        // Once the countdown reaches zero the field holds the target until exit.
        void TrackCold(Zone z, Player p, double elapsed = 0)
        {
            if (!InBlizzard(z,p)) p.buffs.Remove(z.ChillKey);
            else if (!p.buffs.ContainsKey(z.ChillKey))
                p.buffs.Add(z.ChillKey,time + FreezeTime - elapsed);
        }

        void UpdateFields(Player p)
        {
            foreach (var z in EffectZones)
                if (z.spell == "blizzard") TrackCold(z,p);
        }

        // Null means no cold. At the instant of entry the movement penalty is
        // still zero, but healing is already blocked.
        double? Freeze(Player p)
        {
            double? cold = Active(p,"slow") ? .55 : (double?)null;
            foreach (var z in EffectZones)
            {
                if (z.spell != "blizzard" || !InBlizzard(z,p)) continue;
                double strength = 0;
                if (p.buffs.TryGetValue(z.ChillKey,out double deadline))
                    strength = deadline <= time+1e-6 ? 1 : Math.Max(0,1-(deadline-time)/FreezeTime);
                cold = Math.Max(cold ?? 0,strength);
            }
            return cold;
        }

        // Use the same range, direction and strength for physics and the indicator.
        // Resistances apply equally to all incoming pulls, so the direction is
        // unchanged by a shield or the anchor.
        bool FieldPull(Zone field, Player p, double dt, out double x, out double z)
        {
            x = z = 0;
            if (!p.alive) return false;
            if (field.kind == "link")
            {
                if (field.target != p || !field.owner.alive || Protected(p)) return false;
                double d = Gap(p,field.owner);
                if (d <= 5) return false;
                double gain = dt*Math.Min(11*(d-5),115)/d;
                x = (field.owner.x-p.x)*gain;
                z = (field.owner.z-p.z)*gain;
                return true;
            }
            if (field.kind != "vortex" || field.owner == p || Protected(p)) return false;
            double distance = Gap(p,field);
            if (distance > field.r) return false;
            double strength = field.spell == "blackhole" ? 62 : 34;
            x = (field.x-p.x)*dt*strength/Math.Max(distance,1);
            z = (field.z-p.z)*dt*strength/Math.Max(distance,1);
            return true;
        }

        // A displacement spell cancels the chain's impulse but does not
        // shorten the original 0.48 s restriction on ordinary movement.
        void ReleaseHook(Player target)
        {
            if (!Active(target,"hook")) return;
            foreach (var owner in players) target.buffs.Remove(owner.HookKey);
        }

        string HookOwner(Player target)
        {
            if (target.alive && Active(target,"hook"))
                foreach (var owner in players)
                    if (Active(target,owner.HookKey)) return owner.id;
            return null;
        }

        bool PullDirection(Player p, out double x, out double z)
        {
            x = z = 0;
            if (!p.alive) return false;
            bool pulled = false;
            foreach (var field in EffectZones)
            {
                if (!FieldPull(field,p,1,out double dx,out double dz)) continue;
                x += dx;
                z += dz;
                pulled = true;
            }
            (x,z) = Direction(x,z);
            return pulled;
        }

        // Ordinary input and spell movement are separate. A leap, a dash and
        // a blink only need permission to cast. External forces always apply.
        bool CanAct(Player p, int slot) => !Active(p,"stun") && !Active(p,"dance") && !Active(p,"sheep") &&
            !Active(p,slot == 0 ? "disarm" : "silence");

        bool CanMove(Player p, double? cold) => !Active(p,"root") && !Active(p,"hook") &&
            !Active(p,"stun") && !Active(p,"dance") && cold != 1;
        bool CanHeal(Player p) => !Freeze(p).HasValue;
    }
}
