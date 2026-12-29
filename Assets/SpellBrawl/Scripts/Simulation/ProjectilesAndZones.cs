using static System.Math;
using static SpellBrawl.Maps;

namespace SpellBrawl
{
    public sealed partial class Match
    {
        public bool AdvanceShot(Shot s, double dt)
        {
            var p = s.owner;
            string kind = s.kind, spell = s.spell;
            double speed = s.speed;
            if (kind == "swarm" || s.returning)
            {
                var target = s.returning ? p : Closest(p,s,25);
                if (target != null)
                {
                    if (s.returning && Gap(p,s) < .9) return false;
                    double current = Atan2(s.vz,s.vx);
                    double desired = Atan2(target.z-s.z,target.x-s.x);
                    double delta = Atan2(Sin(desired-current),Cos(desired-current));
                    double next = current + (s.returning ? delta : Limit(delta,-4*dt,4*dt));
                    s.vx = Cos(next)*speed;
                    s.vz = Sin(next)*speed;
                }
            }

            double distance = Min(dt,s.left);
            if (map == "ruins")
            {
                double travel = WallRange(s,s.vx/speed,s.vz/speed,distance*speed,s.r*.7);
                if (travel < distance*speed)
                {
                    distance = travel/speed;
                    s.left = 0;
                    if (kind != "fireball")
                        Burst(p,spell,new Point(s.x+s.vx*distance,s.z+s.vz*distance,s.y),.85);
                }
            }
            double sx = s.x, sz = s.z;
            s.x += s.vx*distance;
            s.z += s.vz*distance;
            s.y += (1.04-s.y)*Min(1,dt*6);
            s.left -= dt;
            if (kind == "ricochet" && Hypot(s.x,s.z) > radius && s.bounces > 0 && radius > 1)
            {
                var (nx,nz) = Direction(s.x,s.z);
                double into = nx*s.vx + nz*s.vz;
                if (into > 0)
                {
                    s.x = nx*radius;
                    s.z = nz*radius;
                    s.vx -= 2*into*nx;
                    s.vz -= 2*into*nz;
                    --s.bounces;
                    Burst(p,spell,s,1);
                }
            }
            foreach (var q in players)
            {
                if (!q.alive || p == q || Active(q,"phase")) continue;
                if (s.hits.TryGetValue(q,out double until) && until > time) continue;
                if (q.y > s.y+s.r || q.y+1.8 < s.y-s.r) continue;
                // Sweep the entire segment so a fast shot cannot skip over a target.
                double k = Limit(((q.x-sx)*s.vx + (q.z-sz)*s.vz)/(speed*speed),0,distance);
                if (Hypot(q.x-sx-k*s.vx,q.z-sz-k*s.vz) > .55+s.r) continue;
                if (Active(q,"reflect"))
                {
                    Burst(q,"mirror",s,1.5);
                    if (!s.returning) { s.vx *= -1; s.vz *= -1; }
                    if (kind == "boomerang")
                    {
                        s.returning = false;
                        s.left = BoomerangRange/speed;
                    }
                    else s.left = Max(s.left,1);
                    s.owner = q;
                    s.hits.Clear();
                    return true;
                }
                if (Active(q,"sanctuary")) continue;
                if (kind == "fireball") { s.left = 0; break; }
                if (kind == "hook")
                {
                    Line(p,q,spell);
                    double d = Gap(p,q), scale = Max(0,d-1.6)*3.45/Max(d,.01);
                    q.pushX = q.pushZ = 0;
                    Shove(p,q,"pull",(p.x-q.x)*scale,(p.z-q.z)*scale,3);
                    ReleaseHook(q);
                    Buff(q,"hook",.48);
                    Buff(q,p.HookKey,.48);
                }
                // Apply the cold before the hit can trigger an emergency potion.
                if (kind == "frost") Buff(q,"slow",3);
                Hit(p,q,spell,s.damage,s.vx/speed,s.vz/speed,s.force,kind == "boulder" ? 6 : 0);
                if (kind == "dart") q.poison = new Poison { owner = p, left = 4, next = time+1 };
                if (kind != "boomerang" && kind != "boulder" && kind != "ricochet") return false;
                s.hits[q] = kind == "ricochet" ? time+.5 : double.PositiveInfinity;
            }
            if (s.left > 1e-6) return true;
            if (kind == "fireball") Blast(p,spell,s,3,s.damage,s.force,4);
            if (kind == "boomerang" && !s.returning)
            {
                s.returning = true;
                s.left = 2.3;
                s.hits.Clear();
                return true;
            }
            return false;
        }

        public bool AdvanceZone(Zone z, double dt)
        {
            var p = z.owner;
            var target = z.target;
            string kind = z.kind, spell = z.spell;
            double r = z.r;
            bool opening = z.left == z.duration;
            if (opening) z.next = time;
            bool pulse = z.next <= time+1e-6;
            if (pulse) z.next += .5;
            z.left -= dt;
            if (kind == "link" || kind == "storm" || kind == "quake")
            {
                if (!p.alive) return false;
                z.x = p.x;
                z.z = p.z;
            }

            switch (kind)
            {
                case "anvil":
                    if (!target.alive) return false;
                    z.x = target.x;
                    z.z = target.z;
                    if (z.left > 1e-6) return true;
                    Burst(p,spell,target,r);
                    if (!Protected(target)) Buff(target,"stun",2);
                    return false;
                case "link":
                case "vortex":
                    if (kind == "link" && !target.alive) return false;
                    foreach (var q in players)
                    {
                        if (!FieldPull(z,q,dt,out double dx,out double dz)) continue;
                        Shove(p,q,"pull",dx,dz);
                        Credit(p,q,spell);
                    }
                    break;
                case "storm":
                    if (pulse) Blast(p,spell,z,r,5,4);
                    break;
                case "shield":
                case "heal":
                    if (p.alive && Gap(p,z) <= r)
                    {
                        if (kind == "shield") Buff(p,"sanctuary",.08);
                        else if (pulse) Health(p,2.5,true);
                    }
                    break;
                case "ice":
                    foreach (var q in players)
                    {
                        if (spell == "blizzard") TrackCold(z,q,dt);
                        if (q.alive && q.y < .08 && Gap(q,z) <= r) Buff(q,"ice",.08);
                    }
                    break;
                case "portal":
                {
                    var far = new Point(z.x2,z.z2);
                    foreach (var q in players)
                    {
                        if (!q.alive) continue;
                        Point end = Gap(q,z) <= r ? far : Gap(q,far) <= r ? z : null;
                        // Trigger on entry, preserving any previously accumulated impulse.
                        if (end == null) { z.inside.Remove(q); continue; }
                        if (!z.inside.Contains(q) && !Active(q,"portalLock"))
                        {
                            Teleport(q,end,spell);
                            if (opening && p != q && !Protected(q)) Credit(p,q,spell);
                            Buff(q,"portalLock",.2);
                        }
                        z.inside.Add(q);
                    }
                    break;
                }
                case "mine":
                    if (Enemies(p,z,r).Exists(q => q.y < .6))
                    {
                        Blast(p,spell,z,3.8,22,17,12);
                        return false;
                    }
                    break;
                case "fire":
                    if (pulse)
                    {
                        foreach (var q in Enemies(p,z,r))
                        {
                            if (q.y > .7 || Active(q,"burn")) continue;
                            Hit(p,q,spell,3);
                            Buff(q,"burn",.44);
                        }
                    }
                    break;
            }
            if (z.left > 1e-6) return true;
            switch (spell)
            {
                case "geyser":
                case "meteor":
                {
                    if (kind == "fire") break;
                    bool big = spell == "meteor";
                    Blast(p,spell,z,r,big ? 50 : 18,big ? 28 : 9,big ? 9 : 15);
                    AddZone(p,spell,"fire",z,r,big ? 5 : 3);
                    break;
                }
                case "blackhole": Blast(p,spell,z,r,34,32,8); break;
                case "bomb": Blast(p,spell,z,r,28,21,6); break;
                case "quake": Blast(p,spell,z,r,16,10,9); break;
                case "rewind":
                    if (p.alive) { Teleport(p,z,spell); Health(p,12,true); }
                    break;
            }
            return false;
        }
    }
}
