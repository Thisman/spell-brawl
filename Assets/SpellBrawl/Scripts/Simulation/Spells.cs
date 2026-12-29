using System.Collections.Generic;
using System.Linq;
using static System.Math;
using static SpellBrawl.Maps;

namespace SpellBrawl
{
    public sealed partial class Match
    {
        const double SlapRange = 3, TargetRange = 19, DanceRadius = 15;

        public bool CanJump(Player p, bool leap = false)
        {
            if (leap) return CanAct(p,1);
            return CanMove(p,Freeze(p)) && (p.y <= 0 || (p.Has("feather") && p.jumped < 2));
        }

        void StartJump(Player p, string seq, bool leap = false)
        {
            p.jump = false;
            p.jumped = p.y <= 0 ? 1 : 2;
            p.vy = leap ? 12 : 9.5;
            if (leap)
            {
                p.y = 0;
                p.leap = "aimed";
            }
            else if (p.leap != null) p.leap = "steered";
            Emit("jump",p,"#ffe9cc",p).seq = seq;
            if (p.Has("plume")) Buff(p,"boost",1);
        }

        public void Cast(Player p, int slot, MatchInput aim)
        {
            if (slot < 0 || slot > 4 || slot > p.picks.Length || p.cd[slot] > 1e-6 ||
                !CanAct(p,slot)) return;
            string id = slot != 0 ? p.picks[slot-1] : "bolt";
            if (!Cards.IsSkill(id)) return;

            double ax = aim.ax, az = aim.az, d = aim.d;
            Point Offset(double n) => new Point(p.x+ax*n,p.z+az*n);
            Point Aim(double limit = 24) => Offset(Min(limit,d));
            Player target = null;
            List<Player> group = null;
            if (id is "swap" or "tether" or "chain" or "sheep" or "anvil")
            {
                var candidates = Along(p,ax,az,id == "chain" ? 23 : TargetRange,1.3);
                target = id is "sheep" or "anvil"
                    ? candidates.FirstOrDefault(q => Gap(p,q) <= TargetRange)
                    : candidates.FirstOrDefault();
                if (target == null) return;
            }
            if (id == "shuffle")
            {
                group = Enemies(p,p,16);
                if (group.Count == 0) return;
                group.Insert(0,p);
            }

            const double rageFactor = 1d/3;
            var card = Cards.Get(id);
            p.cd[slot] = slot != 0 ? card.cd * (p.Has("watch") ? .85 : 1)
                : card.cd * (p.Has("glove") ? .75 : 1) * (Active(p,"rage") ? rageFactor : 1);
            if (tuning != null && tuning.Spell == id) p.cd[slot] *= tuning.Cooldown;
            CastAccepted?.Invoke(p,id);
            if (slot != 0) Emit("cast",p,card.color,p,id);

            switch (id)
            {
                case "bolt":
                {
                    if (!p.bot) Emit("shoot",p,card.color,p,id);
                    int bonus = ++p.shotCount % 3 == 0 && p.Has("spark") ? 2 : 1;
                    Shoot(p,id,"bolt",ax,az,23,28,.26*bonus,6*bonus,6*bonus);
                    break;
                }
                case "dash":
                {
                    var dest = Offset(map == "ruins" ? WallRange(p,ax,az,8,.53) : 8);
                    foreach (var q in Along(p,ax,az,8,1)) Hit(p,q,id,10,ax,az,17,5);
                    Line(p,dest,id);
                    LeaveTrail(p,true);
                    p.x = dest.x;
                    p.z = dest.z;
                    LeaveTrail(p);
                    p.pushX = p.pushZ = 0;
                    ReleaseHook(p);
                    UpdateFields(p);
                    break;
                }
                case "blink": Teleport(p,Aim(11),id); break;
                case "rewind": AddZone(p,id,"marker",p,1.4,4); break;
                case "leap":
                    StartJump(p,actionSeq ?? "0",true);
                    p.walkX = ax*Min(d,10);
                    p.walkZ = az*Min(d,10);
                    p.pushX = p.pushZ = 0;
                    ReleaseHook(p);
                    break;
                case "rush": Buff(p,"haste",3); break;
                case "veil": Buff(p,"phase",1.8); break;
                case "recoil":
                    Shoot(p,id,"rocket",ax,az,26,27,.56,18,16);
                    Shove(p,p,"recoil",-ax*24,-az*24,6);
                    break;
                case "hook": Shoot(p,id,"hook",ax,az,31,26,.55,10,0); break;
                case "swap":
                case "shuffle":
                {
                    if (id == "swap") group = new List<Player> { p, target };
                    var spots = group.ConvertAll(q => new Point(q.x,q.z));
                    for (int i = 0; i < group.Count; ++i)
                    {
                        var q = group[i];
                        Teleport(q,spots[(i+1)%spots.Count],id);
                        if (q == p) continue;
                        Credit(p,q,id);
                        if (id == "shuffle") Buff(q,"stun",2);
                    }
                    break;
                }
                case "tether": AddZone(p,id,"link",p,0,5).target = target; break;
                case "repulse": Blast(p,id,p,6,12,31,7); break;
                case "vortex": AddZone(p,id,"vortex",Aim(),6,3); break;
                case "rootfield":
                    Burst(p,id,Aim(),3.6);
                    foreach (var q in Enemies(p,Aim(),3.6))
                    {
                        Buff(q,"root",1.7);
                        Hit(p,q,id,9);
                    }
                    break;
                case "mute":
                    Burst(p,id,p,7);
                    foreach (var q in Enemies(p,p,7)) Buff(q,"silence",3);
                    break;
                case "fireball": Shoot(p,id,id,ax,az,18,Min(26,d),.54,18,13); break;
                case "scatter":
                case "swarm":
                {
                    bool ultimate = id == "swarm";
                    int n = ultimate ? 4 : 3;
                    for (int i = -n; i <= n; ++i)
                    {
                        double a = i * (ultimate ? .45 : .16);
                        double dx = ax*Cos(a)-az*Sin(a), dz = ax*Sin(a)+az*Cos(a);
                        Shoot(p,id,id,dx,dz,ultimate ? 14 : 22,ultimate ? 42 : 13,.25,ultimate ? 7 : 6,4);
                    }
                    break;
                }
                case "ray":
                case "solar":
                {
                    bool solar = id == "solar";
                    double max = solar ? 56 : 30;
                    double range = map == "ruins" ? WallRange(p,ax,az,max) : max;
                    Line(p,Offset(range),id);
                    foreach (var q in Along(p,ax,az,range,solar ? 2 : .5))
                        Hit(p,q,id,solar ? 36 : 14,ax,az,solar ? 34 : 6,solar ? 7 : 0);
                    break;
                }
                case "chain":
                {
                    var visited = new HashSet<Player>();
                    var from = p;
                    while (target != null && visited.Count < 4)
                    {
                        Line(from,target,id);
                        Hit(p,target,id,15);
                        visited.Add(target);
                        from = target;
                        target = Closest(p,from,8,visited);
                    }
                    break;
                }
                case "boomerang": Shoot(p,id,id,ax,az,19,BoomerangRange,.59,12,7); break;
                case "rock": Shoot(p,id,"boulder",ax,az,11,26,1.28,20,25); break;
                case "frost": Shoot(p,id,id,ax,az,22,25,.45,12,5); break;
                case "dart": Shoot(p,id,id,ax,az,30,27,.35,8,2); break;
                case "ricochet": Shoot(p,id,id,ax,az,24,142,.56,12,8,4); break;
                case "ice": AddZone(p,id,"ice",Aim(),6,8); break;
                case "geyser": AddZone(p,id,id,Aim(),3.4,.8); break;
                case "mine": AddZone(p,id,id,Aim(10),1.6,18); break;
                case "bomb": AddZone(p,id,id,Aim(),5,1.6); break;
                case "trail": Buff(p,"trail",4); p.nextTrail = 0; break;
                case "portal":
                {
                    var end = Offset(Limit(d,5,21));
                    var z = AddZone(p,id,id,p,1.4,7);
                    z.x2 = end.x;
                    z.z2 = end.z;
                    z.inside = new HashSet<Player> { p };
                    break;
                }
                case "aegis":
                case "juggernaut":
                {
                    bool berserk = id == "juggernaut";
                    if (berserk)
                    {
                        if (!Active(p,"rage")) p.cd[0] *= rageFactor;
                        Buff(p,"rage",7);
                    }
                    p.shield = Max(p.shield,berserk ? 35 : 26);
                    Buff(p,"shield",berserk ? 7 : 5);
                    break;
                }
                case "heal": AddZone(p,id,id,Aim(12),4.8,5); break;
                case "mirror": Buff(p,"reflect",2.5); break;
                case "slap":
                    foreach (var q in Enemies(p,p,SlapRange))
                    {
                        // A 120-degree swing at body height. Opponents at the
                        // same point are launched in the attacker's direction.
                        var (dx,dz) = Direction(q.x-p.x,q.z-p.z);
                        if (dx == 0 && dz == 0) { dx = ax; dz = az; }
                        if (dx*ax+dz*az < .5 || Abs(q.y-p.y) > 1.8) continue;
                        if (map == "ruins" && WallRange(p,dx,dz,SlapRange) < Gap(p,q)) continue;
                        Hit(p,q,id,15,dx,dz,28,24);
                    }
                    break;
                case "sheep":
                    Line(p,target,id);
                    Buff(target,id,3);
                    break;
                case "anvil":
                    AddZone(p,id,id,target,1,1.5).target = target;
                    break;
                case "blackhole": AddZone(p,id,"vortex",Aim(),10,4); break;
                case "meteor": AddZone(p,id,id,Aim(30),7,1.7); break;
                case "tempest": AddZone(p,id,"storm",p,6,7); break;
                case "quake":
                    for (int i = 0; i < 3; ++i) AddZone(p,id,id,p,8,.35+i);
                    break;
                case "sanctuary": AddZone(p,id,"shield",p,5,6); break;
                case "blizzard":
                {
                    var point = Aim();
                    var field = AddZone(p,id,"ice",point,11,9);
                    foreach (var q in Enemies(p,point,11))
                    {
                        TrackCold(field,q);
                        Hit(p,q,id,22);
                    }
                    break;
                }
                case "dance":
                    Burst(p,id,p,DanceRadius);
                    Buff(p,id,4);
                    foreach (var q in Enemies(p,p,DanceRadius)) Buff(q,id,4);
                    break;
            }
        }
    }
}
