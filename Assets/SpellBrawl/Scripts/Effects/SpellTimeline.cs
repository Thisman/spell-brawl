using System;
using System.Collections.Generic;
using static System.Math;
using ShotShape = SpellBrawl.ProjectileView.Shape;

namespace SpellBrawl
{
    // Match events are one-shot cues. Zones and projectiles are reconstructed
    // from each snapshot, so joining midway does not restart a timed effect.
    public sealed partial class SpellView
    {
        struct Cue
        {
            public BattleEvent e;
            public double at, life;
        }

        readonly List<Cue> cues = new List<Cue>(100);
        readonly Dictionary<string,PlayerState> players = new Dictionary<string,PlayerState>();
        double clock;

        static double Clamp01(double v) => Max(0,Min(1,v));
        static double Fract(double v) => v-Floor(v);

        static Art Impact(string spell) => spell switch
        {
            "chain" => shock, "frost" => frost, "dart" => poison, _ => null
        };

        static Art Explosion(string spell) => spell switch
        {
            "meteor" or "geyser" => eruption,
            "bomb" or "mine" => bomb,
            "fireball" => blast,
            "mirror" => frost,
            _ => null
        };

        static double Lifetime(BattleEvent e)
        {
            switch (e.kind)
            {
                case "cast": return .23;
                case "jump": return .32;
                case "hit": return Impact(e.spell)==null ? .32 : e.spell=="dart" ? .85 : .46;
                case "blink": return .55;
                case "beam": return .26;
                case "heal": return e.amount<2 ? 0 : .48;
                case "burst":
                    if (e.spell=="blackhole") return .78;
                    if (e.spell=="tempest") return .48;
                    return Explosion(e.spell)?.count/Fps ?? .59;
                default: return 0;
            }
        }

        public void Push(BattleEvent[] events)
        {
            if (events == null) return;
            foreach (var e in events)
            {
                double life = Lifetime(e);
                if (life>0) cues.Add(new Cue {e=e,life=life,at=clock});
            }
            if (cues.Count>100) cues.RemoveRange(0,cues.Count-100);
        }

        public void Tick(float dt, MatchState state)
        {
            clock += Min(.15,dt);
            if (aimVisible) patch.material.SetVector("_AimFog", Tint(state.map=="arena" ? "#559da9" : "#b2b9cd"));
            players.Clear();
            foreach (var p in state.players)
                if (p.id!=null) players[p.id]=p;
            AimRings();
            foreach (var z in state.zones ?? Array.Empty<ZoneState>()) DrawZone(z);
            foreach (var s in state.shots ?? Array.Empty<ShotState>())
            {
                if (!templates.TryGetValue(s.kind ?? "",out var template)) template = templates["ball"];
                projectileTint = template.tint;
                DrawShot(s,template);
            }
            projectileTint = UnityEngine.Color.white;
            DrawConditions(state.players,Min(.15,dt));
            int count=0;
            for (int i=0; i<cues.Count; i++)
            {
                var cue = cues[i];
                double t = (clock-cue.at)/cue.life;
                if (t>=1) continue;
                DrawEvent(cue.e,t);
                cues[count++] = cue;
            }
            cues.RemoveRange(count,cues.Count-count);
            patch.Flush();
            ribbon.Flush();
            halo.Flush();
            pixel.Flush();
            conditions.Flush();
        }

        void DrawShot(ShotState shot, ProjectileView style)
        {
            double x=shot.x, y=shot.y, z=shot.z;
            var kind = style.shape;
            string c = shot.color;
            double size = style.scale, r=Max(.175,Min(1.28,shot.r))*size;
            double speed=Sqrt(shot.vx*shot.vx+shot.vz*shot.vz);
            double u=shot.vx/Max(.001,speed), v=shot.vz/Max(.001,speed);
            double t=clock*style.animationSpeed+shot.id;
            int frame=(int)Floor(t*12)%Frames;
            Ground(x,.055,z,r*1.17,Dark,style.shadowOpacity,Ball);
            switch (kind)
            {
                case ShotShape.Hook:
                    if (shot.owner!=null && players.TryGetValue(shot.owner,out var owner))
                        Line(x,y,z,owner.x,owner.y+.91,owner.z,.48,c);
                    Sprite(Shape,Arc,x,y,z,size,size,1,c);
                    break;
                case ShotShape.Boomerang:
                    Sprite(Horizon,frame,x,y,z,1.52*size,1.04*size,1,c);
                    break;
                case ShotShape.Boulder:
                    Sprite(Boulder,frame,x,y,z,2*r,2*r,1,c);
                    Glow(x-u*r,y,z-v*r,r*1.21*style.glowSize,c,.25*style.glowIntensity);
                    return;
                case ShotShape.Rocket:
                case ShotShape.Dart:
                case ShotShape.Frost:
                    Line(x-u*r*2,y,z-v*r*2,x+u*r*2,y,z+v*r*2,r*2.7,c);
                    Sprite(Shape,kind==ShotShape.Rocket ? Ball : Block,x,y,z,2*r,2*r,1,c);
                    break;
                case ShotShape.Bolt:
                case ShotShape.Swarm:
                case ShotShape.Scatter:
                    double diameter=r*(kind==ShotShape.Swarm ? 4.4 : 3.47);
                    Sprite(Star,frame,x,y,z,diameter,diameter,1,c);
                    break;
                case ShotShape.Fireball:
                    Sprite(Fire,frame,x,y+.16,z,r*3.4,r*3.8,1);
                    break;
                default:
                    Sprite(Shape,kind==ShotShape.Ball ? Ball : Bubble,x,y,z,2.4*r,2.4*r,1,c);
                    break;
            }
            // Repeat the core and spark tiles along the projectile's velocity vector.
            double length=Min(2.35,speed*.061)*style.trailLength;
            if (length>0)
            {
                for (int i=1; i<=style.trailSteps; i++)
                {
                    double k=i/(double)style.trailSteps,d=k*length,s=(1.65-k)*r;
                    Sprite(Shape,Ball,x-u*d,y,z-v*d,s,s,.72-.6*k,c);
                }
                for (int i=0; i<style.sparks; i++)
                {
                    double k=Fract(t*2.4+i/(double)style.sparks),s=r*(1-k);
                    Sprite(Shape,Block,x-u*k*length,y+k*r,z-v*k*length,s,s,1-k,c);
                }
            }
            Glow(x,y,z,r*2.1*style.glowSize,c,.32*style.glowIntensity);
        }

        void DrawZone(ZoneState z)
        {
            double x=z.x,b=z.z,r=z.r,left=z.left,duration=z.duration;
            string kind=z.kind,c=z.color;
            double age=Max(0,duration-left),y=.063,fade=Min(1,left*3);
            int frame=(int)Floor(age*12)%Frames;
            if (kind=="link")
            {
                if (z.owner!=null && z.target!=null && players.TryGetValue(z.owner,out var owner)
                    && players.TryGetValue(z.target,out var target) && !target.veil)
                    Line(target.x,target.y+1,target.z,owner.x,owner.y+1,owner.z,.41,c);
                return;
            }
            if (kind is "geyser" or "meteor" or "bomb" or "quake")
            {
                double k=Clamp01(age/Max(.001,duration));
                Ground(x,y,b,r,"#ff334d",.99);
                Ground(x,y,b,r*k,c,.83);
                Ground(x,y,b,r,c,.12+.17*k,Ball);
                if (kind=="meteor")
                {
                    double h=1-k;
                    double diameter=Min(4.6,r*1.12);
                    Sprite(Meteor,frame,x+4*h,.45*diameter+21*h*(1.38-.38*h),b,diameter,diameter,1);
                }
                else Sprite(Star,frame,x,.56,b,1.4,1.4,1,c);
                return;
            }
            if (kind=="portal")
            {
                for (int i=0; i<2; i++)
                {
                    double a=i==1 ? z.x2 : x, d=i==1 ? z.z2 : b;
                    Ground(a,y,d,r,c,fade);
                    Sprite(Horizon,frame,a,1.14,d,1.8*r,2.75,fade,c);
                    Clip(warp,age*Fps%warp.count,a,1.18,d,2.7,fade);
                }
                return;
            }
            if (kind=="mine" || kind=="marker")
            {
                Ground(x,y,b,r,c,fade);
                if (kind=="mine") Sprite(Shape,Bubble,x,.24,b,.89,.55,fade,c);
                else Sprite(Star,frame,x,.66,b,1.14,1.14,fade,c);
                return;
            }

            // The ring always marks the authoritative radius. Fill and warning
            // stamps may animate independently without changing that footprint.
            Ground(x,y,b,r,c,fade);
            switch (kind)
            {
                case "ice":
                    Ground(x,y,b,r,c,.38*fade,Arc);
                    Clip(frost,age*Fps%frost.count,x,.34,b,Min(r*1.6,4),fade);
                    break;
                case "fire":
                    Ground(x,y,b,r,c,.28*fade,Ball);
                    Clip(flame,age*Fps%flame.count,x,.35*r,b,1.8*r,fade);
                    break;
                case "vortex":
                    bool singularity=z.spell=="blackhole";
                    double s=singularity ? r*.78*(.58+.42*Min(1,age*4))*Min(1,.34+left*3.1) : 2.7;
                    Ground(x,y,b,r,c,.36*fade,frame,Horizon);
                    Sprite(Horizon,frame,x,singularity ? 1.8 : .9,b,s,s,fade);
                    break;
                case "storm":
                    double pulse=age*2;
                    for (int i=0; i<2; i++)
                    {
                        double a=(Floor(pulse)+z.id)*19.89+i*PI;
                        Clip(strike,Fract(pulse)*strike.count,x+Cos(a)*r*.82,2.12,b+Sin(a)*r*.82,4.7,fade);
                    }
                    break;
                case "heal":
                    if (age*Fps<heal.count) Clip(heal,age*Fps,x,1.58,b,3.1,fade);
                    Sprite(Heal,frame,x,.73,b,.89,.89,fade);
                    break;
                case "shield":
                    Sprite(Shape,Bubble,x,.15,b,2*r,1.5*r,fade*.56,c);
                    break;
            }
        }

        public void Clear()
        {
            clock=0;
            aimVisible=aimLocked=false;
            projectileTint=UnityEngine.Color.white;
            cues.Clear();
            players.Clear();
            patch?.Clear();
            ribbon?.Clear();
            halo?.Clear();
            pixel?.Clear();
            conditions?.Clear();
            rootStart.Clear();
        }

        void Status(PlayerState p, double dt)
        {
            double x=p.x,y=p.y,z=p.z,t=clock;
            double size = MageModel.VisualScale(p.rage);
            if (p.shield>0 || p.reflect || p.sanctuary)
            {
                string c=p.sanctuary ? Cards.Get("sanctuary").color :
                    p.reflect ? "#6ecaff" : p.rage ? "#ff3745" : "#65ffa1";
                Sprite(Shape,Bubble,x,y+.99*size,z,2.26*size,2.7*size,.98,c);
                if (p.reflect) Sprite(Shape,Arc,x,y+.99*size,z,2.52*size,2.92*size,.8+.18*Sin(t*9),White);
            }
            if (p.stun) Clip(stun,(t*Fps)%stun.count,x,y+2.21*size,z,1.54*size);
            // Use the same end-of-frame sample as the original hit animation.
            if (p.poisoned && p.poisonAge+dt < .85)
                Clip(poison,(p.poisonAge+dt)*poison.count/.85,x,y+1.35*size,z,2.75*size);
        }

        void DrawEvent(BattleEvent e,double t)
        {
            double x=e.x,y=e.y,z=e.z,x2=e.x2,y2=e.y2,z2=e.z2;
            string spell=e.spell,c=e.color;
            double fade=1-t,wave=1-fade*fade*fade;
            switch (e.kind)
            {
                case "beam":
                {
                    double width=spell=="solar" ? 4.8 : spell=="dash" ? 1.65 : 1.15;
                    Line(x,y,z,x2,y2,z2,width*fade,c,.61*fade);
                    Line(x,y,z,x2,y2,z2,width*.54*fade,c,.86);
                    Line(x,y,z,x2,y2,z2,width*.2*fade,White,.99);
                    if (spell=="chain") Clip(shock,t*shock.count,x2,y2,z2,2.1,fade);
                    break;
                }
                case "blink":
                {
                    double frame=Floor(t*warp.count);
                    Clip(warp,warp.count-1-frame,x,y+.37,z,3.2);
                    Clip(warp,frame,x2,y2+.37,z2,3.2);
                    Glow(x,y,z,1.71,c,fade);
                    Glow(x2,y2,z2,1.71,c,fade);
                    break;
                }
                case "burst":
                {
                    double r=e.r,a=Max(y,.09);
                    var art=Explosion(spell);
                    if (r>=3) Ground(x,.09,z,r*wave,c,fade);
                    else if (art==null) Sprite(Shape,Ring,x,a,z,r*2*wave,r*2*wave,fade,c);
                    Glow(x,a+.29,z,Min(4,r),c,fade*.34);
                    if (art!=null)
                    {
                        double size=r*(art==eruption ? 1.52 : art==bomb ? 1.14 : 1.37);
                        double center=art==eruption ? size*.42 : Max(y,size*.29);
                        Clip(art,t*art.count,x,center,z,size);
                    }
                    else if (spell=="blackhole")
                        Sprite(Horizon,Floor(t*Frames),x,1.8,z,r*fade,r*fade,fade);
                    else
                        Sprite(Flash,Floor(t*Frames),x,a+.3,z,r*1.6,r*1.6,fade,c);
                    break;
                }
                case "hit":
                {
                    bool big=e.damage>=14;
                    double s=big ? 1.34 : .82;
                    var art=Impact(spell);
                    // The same poison clip follows the mage between pulses. The
                    // last hit clears the status, so play its final puff here.
                    if (art==poison)
                    {
                        PlayerState victim = null;
                        if (e.target!=null) players.TryGetValue(e.target,out victim);
                        if (victim?.poisoned!=true)
                        {
                            double size = MageModel.VisualScale(victim?.rage==true);
                            Clip(art,t*art.count,x,y+1.35*size,z,2.75*size);
                        }
                    }
                    else if (art!=null) Clip(art,t*art.count,x,y+1,z,2.65);
                    else Sprite(Flash,Floor(t*Frames),x,y+.82,z,s*1.73,s*1.73,1-t*t);
                    Glow(x,y+.72,z,s*1.27,c,fade*.32);
                    break;
                }
                case "jump":
                    Sprite(Flash,Floor(t*Frames),x,y+.16,z,2.3,.86,fade,c);
                    break;
                case "cast":
                    Sprite(Star,Floor(t*Frames),x,y+.79,z,1.6,1.6,fade,c);
                    Glow(x,y+.79,z,.81,c,fade*.33);
                    break;
                case "heal":
                    Sprite(Heal,Floor(t*Frames),x,y+.76+t*1.21,z,.89,.89,fade);
                    Sprite(Shape,Arc,x,y+.12+t*1.21,z,1.56,.54,fade,c);
                    Glow(x,y+.77,z,1.74,c,fade*.56);
                    break;
            }
        }
    }
}
