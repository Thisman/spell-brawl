using System.Collections.Generic;
using static System.Math;

namespace SpellBrawl
{
    public sealed partial class SpellView
    {
        readonly Dictionary<string,double> rootStart = new Dictionary<string,double>();

        void DrawConditions(PlayerState[] roster, double dt, IReadOnlyDictionary<string,MageModel> models)
        {
            foreach (var p in roster)
            {
                if (!p.alive || !p.root) rootStart.Remove(p.id ?? "");
                if (!p.alive) continue;
                Status(p,dt);
                if (p.root) Roots(p);
                int icons = WorldView.IconCount(p);
                if (p.stun || icons>0)
                {
                    // Standalone spell previews can run without a character model.
                    double height = models != null && p.id != null && models.TryGetValue(p.id,out var model)
                        ? model.StandingHeight : 2;
                    Overhead(p,height,icons);
                }
                if (p.pulled) PullDirection(p);
            }
        }

        void Roots(PlayerState p)
        {
            string key = p.id ?? "";
            if (!rootStart.TryGetValue(key,out double start)) rootStart[key] = start = clock;
            double age = clock-start;
            double grow = .8+.2*Min(1,age/.22);
            // Both stamps use the same top-down Warp ring. Its full 48px
            // canvas includes the outer sparks, the cropped core spans 26px.
            FloorMark(p,StatusShape(RootRing),1.55*grow*48/26,"#90ff66",.8,angle:Floor(age*Fps)*.06);
            FloorMark(p,StatusShape(Ring),1.55*grow,"#a4ff59",.96);
        }

        void Overhead(PlayerState p, double height, int icons)
        {
            if (p.stun)
            {
                int cell = stun.start+(int)(clock*Fps)%stun.count;
                Sign(p,cell,0,height+.39,.76*Tile/stun.size);
                height += .82;
            }
            double offset = -.31*(icons-1);
            double lift = height+.34+.025*Sin(clock*4);
            void Icon(int cell, double side = .54)
            {
                Sign(p,cell,offset,lift,side);
                offset += .62;
            }
            if (p.silence) Icon(SilenceIcon);
            if (p.disarmed) Icon(DisarmIcon,.51+.025*Sin(clock*8));
            if (WorldView.ShowShield(p)) Icon(ShieldIcon);
            if (p.reflect) Icon(MirrorIcon);
        }

        void PullDirection(PlayerState p)
        {
            if (p.pullX==0 && p.pullZ==0) return;
            FloorMark(p,Arrow,.97,Cyan,1,1.24,Atan2(-p.pullZ,p.pullX));
        }
    }
}
