using System.Collections.Generic;
using UnityEngine;
using static System.Math;
using static SpellBrawl.StatusSprites.Piece;
using Piece = SpellBrawl.StatusSprites.Piece;

namespace SpellBrawl
{
    public sealed partial class SpellView
    {
        readonly Dictionary<string,double> rootStart = new Dictionary<string,double>();
        Vector3 right, up;

        void DrawConditions(PlayerState[] roster, double dt)
        {
            right = view.transform.right;
            up = view.transform.up;
            foreach (var p in roster)
            {
                if (!p.alive || !p.root) rootStart.Remove(p.id ?? "");
                if (!p.alive) continue;
                Status(p,dt);
                if (p.frozen) Snowdrift(p);
                if (p.root) Roots(p);
                if (p.silence) Part(p,Silence,0,0,.016,height:2.52+.035*Sin(clock*4));
                if (p.disarmed) Shatter(p);
                if (p.pulled) PullDirection(p);
            }
        }

        // Coordinates are relative to the feet in the camera plane. Drawing an
        // effect never depends on screen labels or on neighbouring characters.
        void Part(PlayerState p, Piece piece, double x, double y, double size,
            double angle=0, double alpha=1, bool flip=false, double height=0)
        {
            double scale = MageModel.VisualScale(p.rage);
            size *= scale;
            Vector3 at = WorldView.Position(p) + Vector3.up*(float)(height*scale)
                + right*(float)(x*scale) + up*(float)(y*scale);
            conditions.Add(at.x,at.y,-at.z, (flip ? -1 : 1)*size*StatusSprites.Width*.5,
                size*StatusSprites.Height*.5,Color.white,alpha,
                (int)piece%StatusSprites.Columns,(int)piece/StatusSprites.Columns,.6,angle);
        }

        void Roots(PlayerState p)
        {
            string key = p.id ?? "";
            if (!rootStart.TryGetValue(key,out double start)) rootStart[key] = start = clock;
            double age = clock-start;
            double grow = .24+.76*Min(1,Floor(age*40)/8);
            for (int side=-1; side<=1; side+=2)
            {
                double k = side>0 ? grow : grow*(.78+.22*Min(1,age*3));
                double sway = Sin(clock*4+side)*.04;
                Part(p,Briar,side*.53,.41*k-.04,.048*k,side*(.14+sway),flip:side<0);
                if (age>.075)
                {
                    Part(p,Leaf,side*(.8+sway),.65*k,.035*k,-side*.24,flip:side<0);
                    Part(p,Leaf,side*.42,.81*k,.026*k,side*.24,flip:side>0);
                }
                if (age<.32)
                    for (int i=0; i<4; ++i)
                    {
                        double u = age/.32;
                        Part(p,Leaf,side*(.32+.51*u+i*.13),Sin(u*PI)*(.35+Noise(i)*.63),
                            .015*(1-u),side*(i+u*5));
                    }
            }
            Part(p,Piece.Bind,0,.24*grow-.04,.041*grow,.04*Sin(4*clock));
        }

        void Snowdrift(PlayerState p)
        {
            double cold = Clamp01(p.freeze);
            double size = .026+.015*cold;
            Part(p,Snow,0,5.7*size-.07,size);
            for (int i=0; i<9; ++i)
            {
                double u = Fract(clock*(.63+.33*Noise(i))+i*.618);
                double x = (i%2==0 ? 1 : -1)*(.42+.49*Noise(i+12))+.09*Cos(u*7+i);
                double a = Min(1,Min(u,1-u)*5);
                Part(p,i%3==0 ? Flake : Glint,x,.21+(1-u)*1.66,
                    (i%3==0 ? .022 : .018)*(.7+.4*cold),i%3==0 ? Floor(u*12)*.18 : 0,a);
            }
            for (int i=0; i<3; ++i)
                Part(p,Glint,(i-1)*size*13,.16+size*5,.026*Max(0,Sin(clock*5+i*2.7)));
        }

        void Shatter(PlayerState p)
        {
            // Both fragments start as one diagonal sword above the hat.
            const double height = 2.62;
            double u = Fract(clock*.88);
            double t = Clamp01((u-.3)/.7);
            double alpha = Min(1,(1-u)*5);
            Part(p,Hilt,-.16-.17*t,-.12-.13*t*t,.036,-PI/4+.86*t,alpha,height:height);
            Part(p,Blade,.12+.4*t,.12+t*(.62-1.08*t),.036,-PI/4-4.4*t,alpha,height:height);
            if (t>0 && t<.58)
                for (int j=0; j<7; ++j)
                    Part(p,Ember,t*Cos(j*2.4),t*Sin(j*2.4),.034*(1-t*1.7),j*2.4,height:height);
        }

        void PullDirection(PlayerState p)
        {
            if (p.pullX==0 && p.pullZ==0) return;
            Vector3 origin = WorldView.Position(p)+Vector3.up*(.83f*MageModel.VisualScale(p.rage));
            Vector3 delta = new Vector3((float)p.pullX,0,-(float)p.pullZ);
            Vector3 d = view.WorldToScreenPoint(origin+delta)-view.WorldToScreenPoint(origin);
            double angle = Atan2(d.y,d.x);
            double u = Cos(angle), v = Sin(angle);
            double pulse = .07*Sin(clock*10);
            Part(p,Pull,u*(1.06+pulse),.83+v*(1.06+pulse),.042,angle);
            for (int i=-1; i<=1; i+=2)
            {
                double k = Fract(clock*2.4+i*.21);
                Part(p,Glint,u*(.48+.38*k)-v*i*.19,.83+v*(.48+.38*k)+u*i*.19,.026*Sin(PI*k));
            }
        }
    }
}
