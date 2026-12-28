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
            public int seed;
        }

        struct Scar
        {
            public string owner;
            public double x, z, radius, end;
        }

        readonly List<Cue> cues = new List<Cue>(100);
        readonly List<Scar> scars = new List<Scar>(10);
        readonly Dictionary<string,PlayerState> players = new Dictionary<string,PlayerState>();
        double clock;
        int serial;

        static double Clamp01(double v) => Max(0,Min(1,v));
        static double Fract(double v) => v-Floor(v);
        static double Noise(double i) => Fract(Sin(i*189.175)*18329.34);
        static double Distance(double x,double y,double z) => Sqrt(x*x+y*y+z*z);
        static double Snap(double v) => Floor(v*8+.5)*.125;
        static double Hash(int x,int y) => (unchecked((uint)(x*3020177 ^ y*909791)) >> 6)%97 / 97.0;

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
                if (e.kind=="burst" && e.spell=="meteor") Track(e.owner,e.x,e.z,e.r,5);
                double life = Lifetime(e);
                if (life>0) cues.Add(new Cue {e=e,life=life,at=clock,seed=++serial});
            }
            if (cues.Count>100) cues.RemoveRange(0,cues.Count-100);
        }

        void Track(string owner,double x,double z,double radius,double left)
        {
            var next = new Scar { owner=owner, x=x, z=z, radius=radius, end=clock+left };
            for (int i=0; i<scars.Count; i++)
                if (scars[i].owner==owner) { scars[i]=next; return; }
            scars.Add(next);
        }

        public void Tick(float dt, MatchState state)
        {
            clock += Min(.15,dt);
            patch.material.SetFloat("_SafeRadius",(float)state.radius);
            patch.material.SetFloat("_Isles",state.map=="isles" ? 1 : 0);
            if (aimVisible) patch.material.SetVector("_AimFog", Tint(state.map=="arena" ? "#cc86aa" : "#b2b9cd"));
            players.Clear();
            foreach (var p in state.players)
                if (p.id!=null) players[p.id]=p;
            AimRings();
            var zones = state.zones ?? Array.Empty<ZoneState>();
            foreach (var z in zones)
                if (z.kind=="fire" && z.spell=="meteor") Track(z.owner,z.x,z.z,z.r,z.left);
            for (int i=0; i<scars.Count; i++)
            {
                var m = scars[i];
                double age = clock-m.end;
                if (age>=2.4) { scars.RemoveAt(i--); continue; }
                Ground(m.x,.037,m.z,m.radius,"#100d19",Min(1,(2.4-age)/2.4),.04,.96,-3,Clamp01(-age/5));
            }
            foreach (var z in zones) DrawZone(z);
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
                DrawEvent(cue.e,t,cue.seed);
                cues[count++] = cue;
            }
            cues.RemoveRange(count,cues.Count-count);
            patch.Flush();
            ribbon.Flush();
            halo.Flush();
            pixel.Flush();
            conditions.Flush();
        }

        void Tether(double x,double y,double z,double bx,double by,double bz,string c,bool hook)
        {
            double n = Min(36,Ceiling(Distance(bx-x,by-y,bz-z)*1.6));
            Line(x,y,z,bx,by,bz,hook ? .044 : .025,hook ? Dark : c,.97);
            for (int i=0; i<n; i++)
            {
                double k = Fract((i-clock*3)/n), s = hook ? .079 : .056;
                Sprite(Shape,Ball,x+(bx-x)*k,y+(by-y)*k,z+(bz-z)*k,s*2,s*2,.96,i%3!=0 ? c : White);
            }
        }

        void Bolt(double x,double y,double z,double bx,double by,double bz,string c,double amp,double alpha,double seed)
        {
            double px=x, py=y, pz=z;
            double n = Min(18,Ceiling(Distance(x-bx,y-by,z-bz)*1.45));
            for (int i=1; i<=n; i++)
            {
                double k=i/n, m=i==n ? 0 : amp;
                double ex=x+k*(bx-x)+(Noise(seed+i)-.5)*m;
                double ey=y+k*(by-y)+(Noise(seed-i)-.5)*m;
                double ez=z+k*(bz-z)+(Noise(seed+i+77)-.5)*m;
                double steps=Min(13,Ceiling(Distance(ex-px,ey-py,ez-pz)*8));
                for (int j=0; j<steps; j++)
                    Mote(Snap(px+(ex-px)*j/steps),Snap(py+(ey-py)*j/steps),Snap(pz+(ez-pz)*j/steps),.179,White,alpha);
                Line(px,py,pz,ex,ey,ez,.184,"#55279d",Min(1,alpha*1.9));
                Line(px,py,pz,ex,ey,ez,.124,c,Min(1,alpha*1.72));
                px=ex; py=ey; pz=ez;
            }
        }

        void DrawShot(ShotState shot, ProjectileView style)
        {
            double x=shot.x, y=shot.y, z=shot.z;
            var kind = style.shape;
            string c = shot.color;
            double size = style.scale;
            double r=Max(.175,Min(1.28,shot.r))*size, speed=Distance(shot.vx,0,shot.vz);
            if (speed==0) speed=1;
            double u=shot.vx/speed,v=shot.vz/speed,t=clock*style.animationSpeed+shot.id;
            Ground(x,.055,z,r*1.17,Dark,style.shadowOpacity,.05,1);
            if (kind==ShotShape.Hook)
            {
                if (shot.owner!=null && players.TryGetValue(shot.owner,out var p)) Tether(x,y,z,p.x,p.y+.91,p.z,c,true);
                double dx = u*size, dz = v*size;
                Line(x-dx*.5,y,z-dz*.5,x+dx*.44,y,z+dz*.44,.085*size,c);
                for (int i=-1; i<=1; i+=2)
                    Line(x+dx*.44,y,z+dz*.44,x-dx*.24+dz*.4*i,y,z-dz*.24-dx*.4*i,.125*size,White,1,true);
            }
            else if (kind==ShotShape.Boomerang)
            {
                for (int i=0; i<2; i++)
                {
                    double angle=t*22+i*2.15;
                    Line(x,y,z,x+Cos(angle)*.76*size,y,z+Sin(angle)*.76*size,.14*size,c,1,true);
                }
                Sprite(Shape,Arc,x,y,z,1.42*size,.78*size,.82,c);
            }
            else if (kind==ShotShape.Boulder)
            {
                Sprite(Boulder,Floor(t*12),x,y,z,2*r,2*r,1);
                Sprite(Shape,Arc,x,y,z,r*2.25,r*2.25,.84,c);
                Glow(x-u*r,y,z-v*r,r*1.21*style.glowSize,c,.49*style.glowIntensity);
                return;
            }
            else if (kind==ShotShape.Rocket || kind==ShotShape.Dart || kind==ShotShape.Frost)
            {
                Line(x-u*r*2,y,z-v*r*2,x+u*r*2,y,z+v*r*2,r*.91,c,1,true);
                Line(x,y,z,x+u*r*2.3,y,z+v*r*2.3,r*.48,White,1,true);
                Sprite(Shape,kind==ShotShape.Rocket?Ball:Shard,x,y,z,r*1.56,r*1.56,1,kind==ShotShape.Rocket?"#ffb747":c);
            }
            else
            {
                if (kind==ShotShape.Bolt || kind==ShotShape.Swarm || kind==ShotShape.Scatter)
                {
                    double diameter=r*(kind==ShotShape.Swarm?4.4:3.47);
                    Sprite(Star,Floor(t*12),x,y,z,diameter,diameter,1);
                }
                else if (kind==ShotShape.Fireball) Sprite(Fire,Floor(t*12),x,y+.16,z,r*3.4,r*3.8,1);
                else Sprite(Shape,Ball,x,y,z,2*r,2*r,.98,c);
                if (kind==ShotShape.Swarm)
                {
                    for (int i=0; i<5; i++)
                    {
                        double a=t*7+i*Tau/5;
                        Line(x,y,z,x+r*2.35*Cos(a),y,z+r*2.35*Sin(a),r*.62,Gold,1,true);
                    }
                }
                else if (kind==ShotShape.Orb || kind==ShotShape.Ricochet)
                {
                    Sprite(Shape,Arc,x,y,z,r*3.2,r*3.2,.96,c);
                    Sprite(Shape,Bubble,x,y,z,r*2.76,r*2.76,.77,c);
                }
            }
            double length=Max(.6,Min(2.35,speed*.061))*style.trailLength;
            for (int i=1; i<=style.trailSteps; i++)
            {
                double d=i/(double)style.trailSteps*length,s=(1.03-i*.11)*r;
                Mote(x-u*d,y,z-v*d,s*1.55,i==1?White:c,1-i*.11);
            }
            Glow(x,y,z,r*3.1*style.glowSize,c,.61*style.glowIntensity);
            Glow(x,y,z,r*1.28*style.glowSize,White,.62*style.glowIntensity);
            for (int i=0; i<style.sparks; i++)
            {
                double k=Fract(t*4.8+i/(double)style.sparks), spread=k*r*1.32, h=r*(1-k)*.38;
                Mote(x-u*k*length+v*spread*Sin(i*7),y+spread*Cos(i*4),z-v*k*length-u*spread*Sin(i*7),h*1.6,i%2!=0?White:c,.9);
            }
        }

        void DrawZone(ZoneState z)
        {
            double x=z.x,b=z.z,r=z.r,id=z.id,left=z.left,duration=z.duration;
            string kind=z.kind,c=z.color;
            double time=clock,phase=time+id,y=.063,fade=Min(1,left*3);
            if (kind=="link")
            {
                if (z.owner!=null && z.target!=null && players.TryGetValue(z.owner,out var owner) && players.TryGetValue(z.target,out var target) && !target.veil)
                    Tether(target.x,target.y+1,target.z,owner.x,owner.y+1,owner.z,c,false);
                return;
            }
            if (kind is "geyser" or "meteor" or "bomb" or "quake")
            {
                double k=Clamp01(1-left/duration), pulse=.8+.2*Sin(time*20);
                Ground(x,y,b,r,"#ff334d",.94,.035,.23);
                Ground(x,y,b,r*.9,c,pulse,.047,0,20,time);
                Ground(x,y,b,r*k,c,.96,.045,.36);
                Glow(x,.1,b,1.9,c,pulse);
                if (kind=="meteor")
                {
                    FallingRock(z);
                    Ground(x,y+.017,b,r*.64,"#641730",.56*k,.05,.79);
                    for (int i=0; i<8; i++)
                    {
                        double a=i*Tau/8, arm=r*(1-.18*k);
                        Line(x+Cos(a)*arm,y+.03,b+Sin(a)*arm,x+Cos(a)*r,y+.03,b+Sin(a)*r,.068,Gold,pulse);
                    }
                }
                else if (kind=="bomb")
                {
                    Sprite(Shape,Ball,x,.47,b,.96,.96,1,Dark);
                    Line(x,.69,b,x+.15,1.09,b,.072,Gold);
                    Glow(x+.15,1.09,b,.85,c,pulse);
                    Sprite(Star,Floor(time*12),x+.15,1.09,b,.42,.42,pulse);
                }
                return;
            }
            if (kind=="portal")
            {
                for (int i=0; i<2; i++)
                {
                    double a=i==1 ? z.x2 : x, d=i==1 ? z.z2 : b;
                    Ground(a,y,d,r,Dark,fade,.05,.79);
                    Ground(a,y,d,r,c,fade,.126,.17,7,time*1.7);
                    double w=r*(1.12+.09*Sin(time*5));
                    Sprite(Shape,Ring,a,1.16,d,w,2.3,fade,c);
                    Sprite(Shape,Arc,a,1.16,d,w*.84,2,fade,White);
                    Glow(a,.22,d,r*1.45,c,fade*.81);
                }
                for (int i=0; i<9; i++)
                {
                    double k=Fract(i/9.0+time*.33);
                    Sprite(Shape,Shard,x+(z.x2-x)*k,.19,b+(z.z2-b)*k,.12,.24,fade*.81,c);
                }
                return;
            }
            if (kind=="mine" || kind=="marker")
            {
                Ground(x,y,b,Max(.9,r),c,fade,.065,.17,9,phase);
                if (kind=="mine")
                {
                    Sprite(Shape,Ball,x,.18,b,.76,.44,1,Dark);
                    Sprite(Shape,Ball,x,.31,b,.36,.26,1,c);
                    Glow(x,.41,b,1.03,c,.68+.31*Sin(time*12));
                }
                else
                {
                    Sprite(Shape,Shard,x,.66+.11*Sin(time*4),b,.58,.98,fade,c);
                    Sprite(Shape,Arc,x,.3,b,1.2,.46,fade,White);
                }
                return;
            }

            if (kind=="ice")
            {
                Ground(x,y,b,r,c,fade*.93,.17/r,.89,-1,time*1.6);
                for (int i=0; i<6; i++)
                {
                    double a=i*Tau/6+id,u=Cos(a),v=Sin(a);
                    Line(x,y,b,x+r*.9*u,y,b+r*.9*v,.051,White,.58*fade,true);
                    for (int sign=-1; sign<=1; sign+=2)
                        Line(x+r*.51*u,y,b+r*.51*v,x+r*(.66*u+.15*v*sign),y,b+r*(.66*v-.15*u*sign),.046,White,.64*fade,true);
                    double h=(.34+.16*Sin(phase+i))*fade;
                    Sprite(Shape,Shard,x+r*.94*u,h*.5,b+r*.94*v,.32,h*2,.95,Cyan);
                }
                Ground(x,y,b,r*.96,White,.78*fade,.012);
                return;
            }
            if (kind=="fire")
            {
                bool scorched=z.spell=="meteor";
                if (scorched) Ground(x,y,b,r,"#ff9947",fade,.032,.049,0);
                else Ground(x,y,b,r,c,fade*.91,.091/r,.82,-2);
                double n=Min(28,Ceiling(r*3.75));
                for (int i=0; i<n; i++)
                {
                    double a=i*2.4+id,d=r*Sqrt(i/n),h=fade*(.94+.42*Noise(i+id))*(scorched ? .48+left*.17 : 1);
                    double px=x+d*Cos(a),pz=b+d*Sin(a);
                    Clip(flame,(time*Fps+i)%flame.count,px,h*.44,pz,h,fade);
                    double k=Fract(i*.618+time*1.21);
                    Mote(px+Cos(i)*k*.36,.22+k*.94,pz+Sin(i)*k*.36,.117,Gold,fade*(1-k));
                    if (i%2==0) Glow(px,.19,pz,1.15,c,.49*fade);
                }
                return;
            }
            if (kind=="vortex" && z.spell=="blackhole")
            {
                Ground(x,y,b,r,c,1,.02,.96,-4,time*.31);
                Ground(x,y+.01,b,r,"#ce91ff",.92,.025,.02);
                Ground(x,y+.02,b,r*.93,"#f3c7ff",.85,.017,0,24,time*.42);
                for (int i=0; i<3; i++)
                {
                    double d=1-Fract(time*.68+i/3.0);
                    Ground(x,y+.01,b,r*d,c,d*.61,.058,0,5,-time*2-d*1.8);
                }
                Singularity(z);
                return;
            }
            Ground(x,y,b,r,c,fade*.89,Clamp01(.17/r),.22);
            if (kind=="vortex")
            {
                const double s=.51;
                Sprite(Shape,Ball,x,.8,b,s*2,s*2,.97*fade,Dark);
                Sprite(Shape,Ring,x,.85,b,s*3,s*3,.9*fade,c);
                Glow(x,.82,b,s*3,c,.45*fade);
                for (int i=0; i<4; i++)
                {
                    double k=1-Fract(time*.47+i/4.0);
                    Sprite(Shape,Arc,x,.6+(1-k)*.67,b,r*k*1.6,r*k*.35,k*fade*.75,c);
                }
                for (int i=0; i<20; i++)
                {
                    double k=Fract(time*.62+i/20.0),a=phase*4+i*2.4;
                    Sprite(Shape,Block,x+Cos(a)*(1-k)*r,k*1.1,b+Sin(a)*(1-k)*r,.12,.2,.94*fade,i%2!=0?White:c);
                }
            }
            else if (kind=="storm")
            {
                Ground(x,y,b,r*.96,c,.84*fade,.034,0,8,phase*1.77);
                double pulse=Max(0,duration-left)*2, seed=Floor(pulse)+id;
                for (int i=0; i<2; i++)
                {
                    double a=seed*19.89+i*PI, px=x+Cos(a)*r*.82,pz=b+Sin(a)*r*.82;
                    Clip(strike,Fract(pulse)*strike.count,px,2.12,pz,4.7,fade);
                    Glow(px,.25,pz,1.58,c,fade);
                }
            }
            else if (kind=="heal")
            {
                double frame=(duration-left)*Fps;
                if (frame<heal.count) Clip(heal,frame,x,1.58,b,3.1,fade);
                for (int i=0; i<6; i++)
                {
                    double a=phase*.6+i*2.4,k=Fract(phase*.82+i/6.0);
                    double px=x+Cos(a)*r*.75,pz=b+Sin(a)*r*.75;
                    Sprite(Heal,Floor(time*8),px,k+.24,pz,.69,.69,(1-k)*fade);
                }
            }
            else if (kind=="shield")
            {
                Sprite(Shape,Bubble,x,.15,b,2*r,1.5*r,fade*.69,c);
                Ground(x,y,b,r*.96,White,.56*fade,.013,0,15,-phase*.24);
            }
        }

        public void Clear()
        {
            clock=0;
            serial=0;
            aimVisible=aimLocked=false;
            projectileTint=UnityEngine.Color.white;
            cues.Clear();
            scars.Clear();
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

        void DrawEvent(BattleEvent e,double t,int seed)
        {
            double x=e.x,y=e.y,z=e.z,x2=e.x2,y2=e.y2,z2=e.z2;
            string spell=e.spell,c=e.color;
            double fade=1-t,wave=1-fade*fade*fade,lift=Sin(t*PI);
            switch (e.kind)
            {
                case "beam":
                    if (spell=="chain") Bolt(x,y,z,x2,y2,z2,c,.94,fade,seed+Floor(t*4));
                    else if (spell=="hook") Tether(x,y,z,x2,y2,z2,c,true);
                    else
                    {
                        double r=spell=="solar" ? 1.94 : spell=="dash" ? .42 : .22;
                        Line(x,y,z,x2,y2,z2,r*fade,c,.62*fade);
                        Line(x,y,z,x2,y2,z2,r*.46*fade,c,.86);
                        Line(x,y,z,x2,y2,z2,r*.14*fade,White,.99);
                        double n=Min(26,Ceiling(Distance(x2-x,0,z2-z)));
                        for (int i=0; i<n; i++)
                        {
                            double k=(i+t)/n;
                            Glow(x+(x2-x)*k,y+(y2-y)*k,z+(z2-z)*k,r*1.65+.54,c,.49*fade);
                        }
                    }
                    break;
                case "blink":
                {
                    double frame=Floor(t*warp.count);
                    Clip(warp,warp.count-1-frame,x,y+.37,z,3.2);
                    Clip(warp,frame,x2,y2+.37,z2,3.2);
                    Glow(x,y,z,1.71,c,fade);
                    Glow(x2,y2,z2,1.71,c,fade);
                    for (int i=0; i<15; i++)
                    {
                        double k=(i+t)/15,h=Sin(PI*k)*1.12;
                        Sprite(Shape,Shard,x+(x2-x)*k,y+(y2-y)*k+h,z+(z2-z)*k,.18*fade,.56*fade,.94,i%2!=0 ? White : c);
                    }
                    break;
                }
                case "burst":
                {
                    double r=e.r,a=Max(y,.09);
                    var art=Explosion(spell);
                    if (r>=3) Ground(x,.09,z,r*wave,c,fade,.099*fade+.01,.16);
                    else if (art==null) Sprite(Shape,Ring,x,a,z,r*2*wave,r*2*wave,fade,c);
                    Glow(x,a+.29,z,Min(6,r),c,fade*.89);
                    if (art!=null)
                    {
                        double size=r*(art==eruption ? 1.52 : art==bomb ? 1.14 : 1.37);
                        double center=art==eruption ? size*.42 : Max(y,size*.29);
                        Clip(art,t*art.count,x,center,z,size);
                    }
                    if (spell=="blackhole" || spell=="meteor")
                    {
                        Nova(e,t);
                        Ground(x,.1,z,r*wave,spell=="meteor"?Gold:"#ffd6ff",fade,.04,.03,14,t*.26);
                        if (spell=="blackhole")
                        {
                            Sprite(Shape,Bubble,x,a+.4,z,r*2*wave,r*.92*wave,.86*fade,"#daaaff");
                            Glow(x,1.68,z,4.2,White,Max(0,1-t*6));
                        }
                    }
                    else if (spell=="quake")
                    {
                        for (int i=0; i<24; i++)
                        {
                            double angle=i*2.4,d=r*(.4+Noise(seed+i)*.6),size=lift*.28;
                            Sprite(Shape,Shard,x+d*Cos(angle),a+.14,z+d*Sin(angle),2*size,lift*(1.26+2*Noise(i)),.87,i%2!=0 ? c : White);
                        }
                    }
                    Sparks(x,a,z,c,t,seed,18,r*.91,Min(2.94,r*.59),.139);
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
                    Glow(x,y+.72,z,s*1.7,c,fade*.86);
                    Glow(x,y+.82,z,s*.82,White,fade*.73);
                    Sparks(x,y+.62,z,c,t,seed,big ? 12 : 6,s,.78*s,.092*s);
                    break;
                }
                case "jump":
                    Sprite(Shape,Arc,x,y+.16,z,.8+1.24*wave,.32+.44*wave,fade*.79,c);
                    Sparks(x,y+.09,z,c,t,seed,6,1.12,.28,.091);
                    break;
                case "cast":
                    Glow(x,y+.79,z,1.06,c,fade*.74);
                    Sparks(x,y+.56,z,c,t,seed,6,.83,.44,.073);
                    break;
                case "heal":
                    Sprite(Heal,Floor(t*Frames),x,y+.76+t*1.21,z,.89,.89,fade);
                    Sprite(Shape,Arc,x,y+.12+t*1.21,z,1.56,.54,fade,c);
                    Glow(x,y+.77,z,1.74,c,fade*.56);
                    break;
            }
        }

        void Sparks(double x,double y,double z,string c,double t,int seed,int count,double r,double h,double size)
        {
            double wave=1-(1-t)*(1-t),lift=4*t*(1-t)*h;
            for (int i=0; i<count; i++)
            {
                double n=Noise(seed+i),a=i*2.4+seed;
                double d=(.38+n*.62)*wave*r,s=size*(1-t)*(.66+Noise(i-seed));
                double height=lift*(.35+Noise(seed+37+i)*.65);
                Sprite(Shape,Block,x+Cos(a)*d,y+height,z+Sin(a)*d,s*1.6,s*2.61,1-t*t,i%3!=0 ? c : White);
            }
        }

        void Singularity(ZoneState q)
        {
            double x=q.x,z=q.z,r=q.r,left=q.left,t=clock;
            double grow=.58+.42*Min(1,(q.duration-left)*4);
            double s=r*.78*grow*(.95+.035*Sin(8*t))*Min(1,.34+left*3.1);
            Sprite(Horizon,Floor(t*12),x,1.8,z,s,s,1);
            for (int i=0; i<56; i++)
            {
                double p=(t*.73+i*.618)%1,a=i*2.4+3.1*p+2.6*p*p+t*1.5;
                double d=r*(.95-p*.83), y=.21+1.8*p*p+Sin(i*7+p*4)*p*.38;
                double size=.08+.123*(i%4)/4;
                Mote(x+Cos(a)*d,y,z+Sin(a)*d,size,i%5==0?"#ffe5ab":i%3!=0?"#d190ff":"#7023d2",Min(1,Min(left*8,p*7)));
            }
        }

        void FallingRock(ZoneState q)
        {
            double t=clock,k=q.left/q.duration,x=q.x+4*k,z=q.z,y=3.35+21*k*(1.38-.38*k);
            Sprite(Meteor,Floor(t*14),x,y,z,6.18,7.3,1);
            for (int i=0; i<21; i++)
            {
                double p=(t*2.35+i/21.0)%1,a=i*2.4;
                Mote(x+Cos(a)*2+p*.9,y+p*6,z+Sin(a)*1.7,.21*(1-p)+.05,i%2!=0?"#ff8b38":"#ffce45",1-p);
            }
        }

        void Nova(BattleEvent e,double t)
        {
            double x=e.x,z=e.z,r=e.r,wave=1-(1-t)*(1-t)*(1-t);
            bool collapse=e.spell=="blackhole";
            if (collapse)
            {
                Sprite(Horizon,0,x,1.8,z,3.5*(1-t),3.5*(1-t),Max(0,1-t*6));
                Sprite(Star,Floor(8*t),x,1.8,z,7*(1-t),5*(1-t),Max(0,1-t*2));
                for (int i=0; i<8; i++)
                {
                    double a=i*Tau/8,d=r*wave*.86,size=1.36*(1-t);
                    Sprite(Star,Floor(9*t)+i,x+Cos(a)*d,1.5+Sin(3*a)*wave,z+Sin(a)*d,size,size,1-t);
                }
            }
            for (int i=0; i<49; i++)
            {
                double a=2.4*i,d=(.38+.62*Hash(i,8))*r*wave;
                double h=(.7+4.4*Hash(i,25))*4*t*(1-t)+.3;
                double u=x+d*Cos(a),v=z+d*Sin(a),size=.18+.35*Hash(i,6);
                if (!collapse && i%3==0) Sprite(Fire,Floor(t*13+i),u,h,v,size*3,size*4,1-t*t);
                else Mote(u,h,v,size*(1-t),collapse ? (i%2!=0?"#ca7cff":"#ffefcc") : (i%2!=0?"#281429":"#ffcf3a"),1-t*t);
            }
        }
    }
}
