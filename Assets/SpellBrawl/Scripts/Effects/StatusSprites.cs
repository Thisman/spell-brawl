using UnityEngine;

namespace SpellBrawl
{
    public sealed partial class SpellView
    {
        // Clips are numbered from the top of SpellSheet. The shader addresses
        // rows from the bottom, including the shared row of single-frame motifs.
        const int WarningSign = 139, FailureSign = 140;
        static int StatusShape(int column) => (Rows-1-Shape)*Frames+column;

        void Mark(PlayerState p, int cell, double x, double y, double width, double height,
            string tint=null, double alpha=1, double angle=0, double lift=0)
        {
            // Lift is world vertical. Sideways drift and pull direction live in
            // the camera plane so they stay readable when the camera orbits.
            double scale = MageModel.VisualScale(p.rage);
            Vector3 at = WorldView.Position(p) + Vector3.up*(float)(lift*scale)
                + right*(float)(x*scale) + up*(float)(y*scale);
            conditions.Add(at.x,at.y,-at.z,width*scale*.5,height*scale*.5,Tint(tint),alpha,
                cell%Frames,Rows-1-cell/Frames,.6,angle);
        }
    }
}
