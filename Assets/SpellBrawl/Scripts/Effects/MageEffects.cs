using System.Collections.Generic;
using UnityEngine;
using static System.Math;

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
                if (p.frozen) Freeze(p);
                if (p.root) Roots(p);
                if (p.silence || p.disarmed) Overhead(p);
                if (p.pulled) PullDirection(p);
            }
        }

        void Roots(PlayerState p)
        {
            string key = p.id ?? "";
            if (!rootStart.TryGetValue(key,out double start)) rootStart[key] = start = clock;
            double age = clock-start;
            double grow = .38+.62*Min(1,age/.22);
            // Keep the expanding, branching portion of the warp anchored to the feet.
            int frame = 5+(int)(age*Fps)%5;
            Mark(p,warp.start+frame,0,.49*grow,2.1*grow,1.35*grow,"#90ff66");
            Mark(p,StatusShape(Ring),0,.14*grow,1.46*grow,.51*grow,"#a4ff59",.92);
        }

        void Freeze(PlayerState p)
        {
            static double Noise(double i) => Fract(Sin(i*189.175)*18329.34);
            double cold = Clamp01(p.freeze);
            double size = (.92+.74*cold)*Tile/frost.size;
            int frame = 3+(int)(clock*Fps)%4;
            Mark(p,frost.start+frame,0,.21+.16*cold,size,size*(.58+.22*cold),Cyan,.65+.35*cold);
            int flakes = 4+(int)(4*cold);
            for (int i=0; i<flakes; i++)
            {
                double fall = Fract(clock*(.63+.33*Noise(i))+i*.618);
                double x = (i%2==0 ? 1 : -1)*(.44+.42*Noise(i+12))+.09*Cos(fall*7+i);
                double side = (.21+.13*cold)*Sin(PI*fall);
                Mark(p,StatusShape(Block),x,.22+(1-fall)*1.62,side,side,Cyan,Min(1,side*6));
            }
        }

        void Overhead(PlayerState p)
        {
            // Two active signs share a row but never replace or cover one another.
            double offset = p.silence && p.disarmed ? .43 : 0;
            double height = 2.64+.045*Sin(clock*4);
            if (p.silence) Mark(p,WarningSign,-offset,0,.72,.72,lift:height);
            if (p.disarmed)
            {
                double size = .69+.045*Sin(clock*8);
                Mark(p,FailureSign,offset,0,size,size,lift:height);
            }
        }

        void PullDirection(PlayerState p)
        {
            if (p.pullX==0 && p.pullZ==0) return;
            Vector3 origin = WorldView.Position(p)+Vector3.up*(.83f*MageModel.VisualScale(p.rage));
            Vector3 delta = new Vector3((float)p.pullX,0,-(float)p.pullZ);
            Vector3 d = view.WorldToScreenPoint(origin+delta)-view.WorldToScreenPoint(origin);
            double angle = Atan2(d.y,d.x);
            double radius = .94+.12*Sin(clock*10);
            Mark(p,StatusShape(Shard),Cos(angle)*radius,Sin(angle)*radius,.71,.71,
                Cyan,angle:angle,lift:.83);
        }
    }
}
