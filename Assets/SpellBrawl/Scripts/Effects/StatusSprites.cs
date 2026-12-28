using UnityEngine;
using static System.Math;

namespace SpellBrawl
{
    public sealed partial class SpellView
    {
        // Clips are numbered from the top of SpellSheet. The shader addresses
        // rows from the bottom, including the shared row of single-frame motifs.
        const int ShieldIcon = 137, MirrorIcon = 138, SilenceIcon = 139, DisarmIcon = 140, Arrow = 143;
        static int StatusShape(int column) => (Rows-1-Shape)*Frames+column;

        void Sign(PlayerState p, int cell, double offset, double lift, double side)
        {
            double scale = MageModel.VisualScale(p.rage);
            Vector3 at = WorldView.Position(p) + Vector3.up*(float)(lift*scale)
                + view.transform.right*(float)(offset*scale);
            double radius = side*scale*.5;
            conditions.Add(at.x,at.y,-at.z,radius,radius,Color.white,1,
                cell%Frames,Rows-1-cell/Frames,.6);
        }

        // A negative depth bias selects the XZ plane in the status pass.
        // Ground markers retain their own capacity even if decals are full.
        void FloorMark(PlayerState p, int cell, double side, string tint, double alpha,
            double distance=0, double angle=0)
        {
            double scale = MageModel.VisualScale(p.rage);
            double radius = side*scale*.5;
            conditions.Add(p.x+Cos(angle)*distance*scale,.04,p.z-Sin(angle)*distance*scale,
                radius,radius,Tint(tint),alpha,cell%Frames,Rows-1-cell/Frames,-1,angle);
        }
    }
}
