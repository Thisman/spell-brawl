using System;
using System.Collections.Generic;
using static System.Math;
using UnityEngine;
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
                case "hit":
                    if (e.spell=="tempest") return .48;
                    return Impact(e.spell)==null ? .32 : e.spell=="dart" ? .85 : .46;
                case "blink": return .55;
                case "beam": return e.spell=="hook" ? 0 : .26;
                case "heal": return e.amount<2 ? 0 : .48;
                case "burst":
                    if (e.spell=="blackhole") return .78;
                    if (e.spell=="tempest") return 0; // Each actual hit carries a bolt.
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

        public void Tick(float dt, MatchState state, IReadOnlyDictionary<string,MageModel> models = null)
        {
            clock += Min(.15,dt);
            if (aimVisible) patch.material.SetVector("_AimFog", Tint(state.map=="arena" ? "#559da9" : "#b2b9cd"));
            players.Clear();
            foreach (var p in state.players)
                if (p.id!=null) players[p.id]=p;
            AimRings();
            foreach (var z in state.zones ?? Array.Empty<ZoneState>()) DrawZone(z,models);
            foreach (var s in state.shots ?? Array.Empty<ShotState>())
            {
                if (!templates.TryGetValue(s.kind ?? "",out var template)) template = templates["ball"];
                projectileTint = template.tint;
                DrawShot(s,template);
            }
            projectileTint = UnityEngine.Color.white;
            DrawConditions(state.players,Min(.15,dt),models);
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
            FlushModels();
        }

        static Vector3 ChainAnchor(PlayerState mage) =>
            WorldView.Position(mage)+Vector3.up*(float)MageModel.VisualScale(mage.rage);

        void DrawShot(ShotState shot, ProjectileView style, bool preview=false)
        {
            double x=shot.x, y=shot.y, z=shot.z;
            var kind = style.shape;
            string c = shot.color;
            double size = style.scale, r=Max(.175,Min(1.28,shot.r))*size;
            if (kind==ShotShape.Frost) r*=.7;
            double speed=Sqrt(shot.vx*shot.vx+shot.vz*shot.vz);
            double u=shot.vx/Max(.001,speed), v=shot.vz/Max(.001,speed);
            double t=clock*style.animationSpeed+shot.id;
            int frame=(int)Floor(t*12)%Frames;
            var at = WorldView.Position(shot);
            var heading = new Vector3((float)u,0,(float)-v);
            Ground(x,.055,z,r*1.17,Dark,style.shadowOpacity,Ball);
            switch (kind)
            {
                case ShotShape.Hook:
                    Vector3? source = shot.owner!=null && players.TryGetValue(shot.owner,out var owner)
                        ? ChainAnchor(owner) : preview ? at-heading*3 : null;
                    Hook(at,heading,(float)r,source);
                    return;
                case ShotShape.Boomerang:
                    Sprite(Shots,7-Abs(frame%4-2),x,y,z,1.52*size,1.04*size,1,c);
                    break;
                case ShotShape.Boulder:
                    // Project world position onto the rolling axis of travel.
                    // This reconstructs the same pose from a mid-flight snapshot.
                    double distance = preview ? clock*speed : x*u+z*v;
                    at.y = (float)r;
                    RollingRock(at,heading,(float)r,(float)distance*style.animationSpeed);
                    Glow(x-u*r,r,z-v*r,r*1.21*style.glowSize,c,.25*style.glowIntensity);
                    return;
                case ShotShape.Frost:
                    Icicle(at,heading,(float)(r*5.2));
                    break;
                case ShotShape.Rocket:
                case ShotShape.Dart:
                    Line(x-u*r*2,y,z-v*r*2,x+u*r*2,y,z+v*r*2,r*2.7,c);
                    Sprite(Shape,kind==ShotShape.Rocket ? Ball : Block,x,y,z,2*r,2*r,1,c);
                    break;
                case ShotShape.Swarm:
                    GoldStar(at,(float)(r*2.25),(float)(t*3));
                    break;
                case ShotShape.Bolt:
                case ShotShape.Scatter:
                    Sprite(Star,frame,x,y,z,r*3.47,r*3.47,1,c);
                    break;
                case ShotShape.Fireball:
                    // The loop points up from its bright core. Aim the lower
                    // end along the shot, including after a reflection.
                    var direction = view.transform.InverseTransformDirection(heading);
                    double angle = Atan2(direction.x,-direction.y);
                    pixel.Add(x,y,z,r*1.8,r*1.8,projectileTint,1,Floor(t*Fps)%5,Shots,2,angle);
                    Glow(x,y,z,r*2.1*style.glowSize,c,.32*style.glowIntensity);
                    return;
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

        void DrawZone(ZoneState z,IReadOnlyDictionary<string,MageModel> models)
        {
            double x=z.x,b=z.z,r=z.r,left=z.left,duration=z.duration;
            string kind=z.kind,c=z.color;
            double age=Max(0,duration-left),y=.063,fade=Min(1,left*3);
            int frame=(int)Floor(age*12)%Frames;
            if (kind=="anvil")
            {
                if (z.target==null || !players.TryGetValue(z.target,out var victim) || !victim.alive) return;
                // Reconstruct from the remaining time even after late join or rebase.
                double drop=Clamp01(1-left/.45);
                double head=models!=null && models.TryGetValue(victim.id,out var model)
                    ? model.StandingHeight : victim.sheep ? 2*SheepModel.HeightRatio : 2;
                double height=head*MageModel.VisualScale(victim.rage)+1.4*(1-drop*drop);
                Anvil(WorldView.Position(victim)+Vector3.up*(float)height);
                Ground(victim.x,y,victim.z,r,"#ff4a42",1);
                Ground(victim.x,y,victim.z,r*Clamp01(left/duration),White,.94);
                for (int i=-1;i<=1;i++)
                {
                    double offset=i*.56;
                    double a=victim.x+view.transform.right.x*offset,bz=victim.z-view.transform.right.z*offset;
                    Line(a,victim.y+height+1,bz,a,victim.y+height+1.4+.55*drop,bz,.12,Cyan,drop*.8);
                }
                return;
            }
            if (kind=="link")
            {
                if (z.owner!=null && z.target!=null && players.TryGetValue(z.owner,out var owner)
                    && players.TryGetValue(z.target,out var target) && !target.veil)
                    Chain(ChainAnchor(owner),ChainAnchor(target),tether:true);
                return;
            }
            if (kind is "geyser" or "meteor" or "bomb" or "quake")
            {
                double k=Clamp01(age/Max(.001,duration));
                Ground(x,y,b,r,"#ff334d",.99);
                Ground(x,y,b,r*k,c,.83);
                Ground(x,y,b,r,c,.12+.17*k,Ball);
                if (kind=="meteor") FallingRock(x,b,1-k,age);
                else Sprite(Star,frame,x,.56,b,1.4,1.4,1,c);
                return;
            }
            if (kind=="portal")
            {
                // Open once, keep the aperture intact, then dissolve the rim.
                // Derive the frame from zone age so joining won't reopen it.
                int gate = left<2/Fps ? (left<1/Fps ? 7 : 6)
                    : age<3/Fps ? (int)(age*Fps) : 5-Abs((int)((age-3/Fps)*6)%4-2);
                for (int i=0; i<2; i++)
                {
                    double a=i==1 ? z.x2 : x, d=i==1 ? z.z2 : b;
                    string tint=i==0 ? "#ff64b7" : "#b276ff";
                    Ground(a,y,d,r,tint,fade);
                    Sprite(Portal,gate,a,1.34,d,1.75*r,3.55,Min(1,left*Fps),tint);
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
            Ground(x,y,b,r,c,kind=="ice" ? 1 : fade);
            switch (kind)
            {
                case "ice":
                    if (r>0) patch.Add(x,y,b,r,r,Tint(c),.93,.17/r,.89,-1);
                    break;
                case "fire":
                    // The initial burst already plays the geyser or meteor eruption.
                    // Each trail stamp has its own one-second sequence and age.
                    Ground(x,y,b,r,c,.28*fade,Ball);
                    if (z.spell=="trail" && age<1)
                        Clip(flame,age*flame.count,x,.63*r,b,1.8*r,fade);
                    break;
                case "vortex":
                    DrawVortex(z,age,fade);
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

        void DrawVortex(ZoneState zone, double age, double fade)
        {
            double x=zone.x,z=zone.z,r=zone.r;
            bool hole=zone.spell=="blackhole";
            if (hole)
            {
                double grow=.58+.42*Min(1,age*4);
                double s=r*.78*grow*(.95+.035*Sin(8*age))*Min(1,.34+zone.left*3.1);
                patch.Add(x,.063,z,r,r,Tint(zone.color),fade,.02,.96,-4,age*.31);
                Sprite(Horizon,Floor(age*12),x,1.8,z,s,s,1);
            }
            else
            {
                const int funnel=141;
                double side=3.25+.12*Sin(age*9);
                Sprite(Rows-1-funnel/Frames,funnel%Frames,x,1.38,z,side,side,.45*fade);
            }
            // Draw the inward spiral as particles that rise towards the eye.
            int count=hole ? 56 : 32;
            double opacity=hole ? 1 : .6;
            for (int i=0; i<count; i++)
            {
                double p=Fract(age*.73+i*.618),a=i*2.4+3.1*p+2.6*p*p+age*1.5;
                double d=r*(.95-p*.83), y=.21+1.8*p*p+Sin(i*7+p*4)*p*.38;
                double size=.08+.123*(i%4)/4;
                string tint=hole ? i%5==0 ? "#ffe5ab" : i%3!=0 ? "#d190ff" : "#7023d2"
                    : i%3==0 ? "#548dff" : Cyan;
                Sprite(Shape,Block,x+Cos(a)*d,y,z+Sin(a)*d,size,size,opacity*Min(fade,p*7),tint);
            }
        }

        void FallingRock(double x,double z,double remaining,double age)
        {
            x+=4*remaining;
            double y=3.35+21*remaining*(1.38-.38*remaining);
            Sprite(Meteor,Floor(age*14),x,y,z,6.18,7.3,1);
            for (int i=0; i<21; i++)
            {
                double p=Fract(age*2.35+i/21.0),a=i*2.4,size=.21*(1-p)+.05;
                Sprite(Shape,Block,x+Cos(a)*2+p*.9,y+p*6,z+Sin(a)*1.7,size,size,1-p,
                    i%2!=0 ? "#ff8b38" : "#ffce45");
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
            ClearModels();
            rootStart.Clear();
        }

        void Status(PlayerState p, double dt)
        {
            double x=p.x,y=p.y,z=p.z;
            double size = MageModel.VisualScale(p.rage);
            if (p.hookOwner!=null && players.TryGetValue(p.hookOwner,out var caster))
                Chain(ChainAnchor(caster),ChainAnchor(p));
            // Use the same end-of-frame sample as the original hit animation.
            if (p.poisoned && p.poisonAge+dt < .85)
                PoisonClip((p.poisonAge+dt)/.85,x,y,z,size);
        }

        void PoisonClip(double progress, double x, double y, double z, double scale)
        {
            int frame = Min(poison.count-1,(int)(Clamp01(progress)*poison.count));
            int cell = poison.start+frame;
            double radius = 2.75*scale*.5;
            // The ring occupies the bottom 16 rows of the first seven frames.
            // Anchor both parts at the feet, including on the last poison hit.
            if (frame<7)
                pixel.Add(x,y+.04,z,radius,radius,UnityEngine.Color.white,1,cell%Frames,Rows-1-cell/Frames,-1);
            pixel.Add(x,y+.04,z,radius,radius,UnityEngine.Color.white,1,cell%Frames,Rows-1-cell/Frames,1);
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
                    if (spell=="dance")
                    {
                        for (int i=0;i<24;i++)
                        {
                            double angle=i*PI/12,d=r*wave;
                            Sprite(Star,Floor(t*Frames)+i,x+Cos(angle)*d,a+.6+wave,z+Sin(angle)*d,
                                1.4,1.4,fade,i%2==0 ? c : Cyan);
                        }
                    }
                    else if (spell=="anvil")
                    {
                        Sprite(Flash,Floor(t*Frames),x,y+1.74,z,3.2,2.4,fade);
                        for (int i=0;i<9;i++)
                        {
                            double angle=i*2.4,d=wave*(1.1+.4*(i%3));
                            Sprite(Shape,Block,x+Cos(angle)*d,y+1.64+4*t*fade-1.6*t*t,z+Sin(angle)*d,
                                .13,.2,fade,"#ffd769");
                        }
                    }
                    else if (art!=null)
                    {
                        double size=r*(art==eruption ? 1.52 : art==bomb ? 1.14 : 1.37);
                        double center=art==eruption ? size*.42 : Max(y,size*.29);
                        Clip(art,t*art.count,x,center,z,size);
                    }
                    else if (spell=="blackhole")
                    {
                        Sprite(Horizon,0,x,1.8,z,3.5*fade,3.5*fade,Max(0,1-t*6));
                        Sprite(Star,Floor(8*t),x,1.8,z,7*fade,5*fade,Max(0,1-t*2));
                        for (int i=0; i<8; i++)
                        {
                            double angle=i*PI/4,d=r*wave*.86,size=1.36*fade;
                            Sprite(Star,Floor(9*t)+i,x+Cos(angle)*d,1.5+Sin(3*angle)*wave,
                                z+Sin(angle)*d,size,size,fade);
                        }
                    }
                    else
                        Sprite(Flash,Floor(t*Frames),x,a+.3,z,r*1.6,r*1.6,fade,c);
                    break;
                }
                case "hit":
                {
                    bool big=e.damage>=14;
                    double s=big ? 1.34 : .82;
                    var art=Impact(spell);
                    if (spell=="tempest") Clip(strike,t*strike.count,x,2.12,z,4.7);
                    else if (art==poison)
                    {
                        // The same poison clip follows the mage between pulses. The
                        // last hit clears the status, so play its final puff here.
                        PlayerState victim = null;
                        if (e.target!=null) players.TryGetValue(e.target,out victim);
                        if (victim?.poisoned!=true)
                        {
                            double size = MageModel.VisualScale(victim?.rage==true);
                            if (victim?.alive==true) PoisonClip(t,victim.x,victim.y,victim.z,size);
                            else PoisonClip(t,x,y,z,size);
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
