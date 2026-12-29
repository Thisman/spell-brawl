using System;
using System.Collections.Generic;
using System.Linq;
using static System.Math;
using static SpellBrawl.Maps;

namespace SpellBrawl
{
    public sealed partial class Match
    {
        const string EdgeColor = "#ff465d";
        const double BoomerangRange = 17;

        BattleEvent Emit(string kind, Point at, string tint, Player owner, string spell = null)
        {
            var e = new BattleEvent
            {
                kind = kind, color = tint, owner = owner?.id, spell = spell,
                x = Quantize(at.x), y = Quantize(at.y), z = Quantize(at.z)
            };
            if (kind == "cast" || kind == "beam" || kind == "blink" || kind == "burst" || kind == "shoot")
                e.seq = actionSeq;
            events.Add(e);
            return e;
        }

        void Line(Player p, Point q, string spell, string kind = "beam")
        {
            var e = Emit(kind,p,Cards.Get(spell).color,p,spell);
            e.y = Quantize(p.y+1);
            e.x2 = Quantize(q.x);
            e.y2 = Quantize(q.y+1);
            e.z2 = Quantize(q.z);
        }

        void Burst(Player p, string spell, Point at, double r)
        {
            Emit("burst",at,Cards.Get(spell).color,p,spell).r = r;
        }

        // Stable keys for deduplicating multiplayer prediction, independent of world serials.
        string Origin()
        {
            if (actionSeq != null) return "a"+actionSeq+"."+child++;
            return sourceOrigin == null ? null : Source+".child";
        }

        public Zone AddZone(Player p, string spell, string kind, Point at, double r, double duration)
        {
            var z = new Zone
            {
                id = ++serial, origin = Origin() ?? "z"+serial, owner = p, spell = spell, kind = kind,
                x = at.x, z = at.z, r = r, duration = duration, left = duration, next = time,
                color = Cards.Get(spell).color
            };
            zones.Add(z);
            return z;
        }

        void LeaveTrail(Player p, bool corner = false)
        {
            if (!Active(p,"trail")) return;
            // Sample the corner before dashing. Teleports restart at the destination.
            double dx = p.nextTrail != 0 ? p.x - p.trailX : 0;
            double dz = p.nextTrail != 0 ? p.z - p.trailZ : 0;
            double distance = Hypot(dx,dz);
            const double spacing = 2.2;
            if (time < p.nextTrail && distance < (corner ? spacing/2 : spacing)) return;
            int count = Max(1,Nearest(distance/spacing));
            for (int i = 0; i < count; ++i)
                AddZone(p,"trail","fire",new Point(p.x-dx*i/count,p.z-dz*i/count),1.65,3);
            p.trailX = p.x;
            p.trailZ = p.z;
            p.nextTrail = time + .32;
        }

        public void Buff(Player p, string status, double seconds)
        {
            if (status == "sheep" && !p.buffs.ContainsKey(status)) SuppressItems(p);
            p.buffs.TryGetValue(status,out double until);
            p.buffs[status] = Max(until,time+seconds);
        }

        public bool Active(Player p, string status)
            => p.buffs.TryGetValue(status,out double until) && until > time+1e-6;

        // Both effects protect against attacks. Only Ghost Form removes the
        // body from projectile collisions, including reflection by Mirror.
        bool Protected(Player p) => Active(p,"phase") || Active(p,"sanctuary");

        public void Health(Player p, double amount, bool show = false)
        {
            if (winner != null || !p.alive || p.hp >= p.maxHp || !CanHeal(p)) return;
            double heal = Min(amount,p.maxHp-p.hp);
            p.hp += heal;
            p.healed += heal;
            if (show)
            {
                var e = Emit("heal",p,"#76ff96",p);
                e.amount = Nearest(heal);
                e.applied = heal;
            }
        }

        public void Kill(Player q, Player p)
        {
            if (winner != null) return;
            // Only confirmed checkpoints may eliminate a player or end a network round.
            if (preview) { q.hp = 1; return; }
            q.alive = false;
            q.hp = q.vx = q.vz = q.vy = 0;
            if (p != null && p != q) ++p.kills;
            Emit("death",q,p != null ? "#ffb058" : EdgeColor,p,p != null ? q.creditSpell : null).target = q.id;
        }

        public void Shove(Player p, Player q, string kind, double x, double z, double lift = 0)
        {
            double power = kind == "push" && p.Has("horn") ? 1.3 : 1;
            double scale = p == q ? 1 : power * (q.Has("anchor") ? .65 : 1) * (q.shield > 0 ? .45 : 1);
            q.pushX += x*scale;
            q.pushZ += z*scale;
            if (lift > 0) q.vy = Max(q.vy,lift*scale);
        }

        void Credit(Player p, Player q, string spell)
        {
            q.lastHit = p;
            q.creditSpell = spell;
            q.creditUntil = time+5;
        }

        public bool Hit(Player p, Player q, string spell, double damage, double dx = 0, double dz = 0,
                        double force = 0, double lift = 0)
        {
            if (winner != null || !q.alive || (p != null && (p == q || Protected(q)))) return false;
            double blocked = 0;
            if (p != null)
            {
                if (force != 0 || lift != 0) Shove(p,q,"push",dx*force,dz*force,lift);
                if (tuning != null && tuning.Spell == spell) damage *= tuning.Damage;
                damage *= (p.Has("glass") ? 1.15 : 1) * (q.Has("plate") ? .85 : 1);
                blocked = Min(q.shield,damage);
                damage -= blocked;
                q.shield -= blocked;
                Credit(p,q,spell);
            }
            double applied = Min(q.hp,damage);
            if (applied > 0)
            {
                q.lastDamage = time;
                if (p != null && p.Has("fang")) Health(p,applied*.15);
            }
            q.hp -= damage;
            var e = Emit("hit",q,p != null ? Cards.Get(spell).color : EdgeColor,p,spell);
            e.strike = Source ?? (actionSeq != null ? "instant"+actionSeq :
                p == null ? "lava"+(++q.lavaOrdinal) :
                spell == "dart" ? "dot"+(++q.dotOrdinal) : "tick"+(++q.hitOrdinal));
            e.target = q.id;
            e.damage = Nearest(damage);
            e.applied = applied;
            e.blocked = blocked;
            e.push = force != 0 || lift != 0 || spell == "hook";
            if (q.hp <= 0) Kill(q,p ?? (q.creditUntil > time ? q.lastHit : null));
            else if (q.hp < q.maxHp*.25 && q.Has("potion") && !q.usedPotion && CanHeal(q))
            {
                q.usedPotion = true;
                Health(q,35,true);
            }
            return true;
        }

        // Select the whole group before applying damage, preserving roster order on equal distances.
        List<Player> Enemies(Player p, Point at, double r)
        {
            var targets = new List<Player>();
            foreach (var q in players)
                if (q.alive && p != q && Gap(at,q) <= r && !Protected(q)) targets.Add(q);
            return targets;
        }

        Player Closest(Player p, Point at, double r, HashSet<Player> exclude = null)
        {
            Player closest = null;
            foreach (var q in players)
            {
                if (!q.alive || p == q || Protected(q) || exclude?.Contains(q) == true) continue;
                double d = Gap(q,at);
                if (d > r || (d == r && closest != null)) continue;
                closest = q;
                r = d;
            }
            return closest;
        }

        IEnumerable<Player> Along(Player p, double ax, double az, double range, double width)
        {
            if (map == "ruins") range = WallRange(p,ax,az,range);
            double Ahead(Player q) => (q.x-p.x)*ax + (q.z-p.z)*az;
            return Enemies(p,p,range+.5)
                .Where(q => Ahead(q) >= 0 && Abs((q.x-p.x)*az - (q.z-p.z)*ax) < width+.55)
                .OrderBy(Ahead);
        }

        public void Blast(Player p, string spell, Point at, double r, double damage, double force, double lift = 0)
        {
            Burst(p,spell,at,r);
            foreach (var q in Enemies(p,at,r+.35))
            {
                var (dx,dz) = Direction(q.x-at.x,q.z-at.z);
                if (dx == 0 && dz == 0) { dx = p.ax; dz = p.az; }
                Hit(p,q,spell,damage,dx,dz,force,lift);
            }
        }

        public void Teleport(Player p, Point at, string spell)
        {
            Line(p,at,spell,"blink");
            if (Active(p,"trail")) p.nextTrail = 0;
            p.x = at.x;
            p.z = at.z;
            if (map == "ruins") ResolvePillars(p);
            p.walkX = p.walkZ = 0;
            if (spell != "portal")
            {
                p.pushX = p.pushZ = 0;
                ReleaseHook(p);
            }
            UpdateFields(p);
        }

        public void Shoot(Player p, string spell, string kind, double ax, double az, double speed,
                          double range, double r, double damage, double force, int bounces = 0)
        {
            if ((kind == "bolt" || kind == "scatter") && p.Has("lens"))
            {
                speed *= 1.35;
                range *= 1.35;
            }
            int id = ++serial;
            string action = Origin();
            string origin = action != null ? action+"."+Array.IndexOf(players,p) : "s"+id;
            shots.Add(new Shot
            {
                id = id, origin = origin, owner = p, kind = kind, spell = spell, color = Cards.Get(spell).color,
                x = p.x, y = 1.04+p.y, z = p.z, vx = ax*speed, vz = az*speed, speed = speed, r = r,
                damage = damage, force = force, left = range/speed, bounces = bounces
            });
        }
    }
}
