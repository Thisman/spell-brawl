using System;
using UnityEngine;
using static UnityEngine.Mathf;

namespace SpellBrawl
{
    // One bounded, client-side paint layer per match. Coordinates are simulation
    // x,z throughout, matching the UV axes of the floor and foliage shaders.
    internal sealed class GroundMarks
    {
        const int Density = 8;
        internal const int Size = 48*Density;
        internal byte[] Pixels { get; private set; }
        internal int Revision { get; private set; }

        internal void Clear()
        {
            if (Pixels == null) return;
            Pixels = null;
            Revision++;
        }

        internal bool Burned(float x,float z)
        {
            int u = FloorToInt(x*Density+Size/2), v = FloorToInt(z*Density+Size/2);
            return Pixels != null && u >= 0 && u < Size && v >= 0 && v < Size && Pixels[v*Size+u] != 0;
        }

        internal void Apply(MatchState state)
        {
            foreach (var e in state.events ?? Array.Empty<BattleEvent>())
            {
                if (e.predicted) continue;
                // The storm burst is centered on its caster. Each confirmed
                // hit records the bolt's position before knockback.
                if (e.kind == "hit" && e.spell == "tempest")
                    Stamp(e,1,false);
                else if (e.kind == "burst" && e.spell is "fireball" or "mine" or "bomb" or "meteor" or "geyser" or "blackhole")
                    Stamp(e,e.r,false);
            }

            if (state.zones == null) return;
            foreach (var zone in state.zones)
                if (zone.kind == "fire") Stamp(zone,zone.r,false);
            if (Pixels == null) return;
            // A healing field also works at full HP, without any heal event.
            // Process it last so overlap is independent of zone order.
            foreach (var zone in state.zones)
                if (zone.kind == "heal") Stamp(zone,zone.r,true);
        }

        // Anchor the noise in terrain texels. Overlapping flames and repeated
        // snapshots always meet the same patches of grass.
        static float Grain(int x,int z)
        {
            uint h = unchecked((uint)x*0x9e3779b1u + (uint)z*0x85ebca77u);
            h = unchecked((h ^ (h>>16))*0x7feb352du);
            return (h>>24)*(1f/255)-.5f;
        }

        static float Patch(float x,float z)
        {
            int u = (int)x, v = (int)z;
            float left = Grain(u,v), right = Grain(u+1,v);
            float a = left+(right-left)*(x-u);
            left = Grain(u,v+1);
            right = Grain(u+1,v+1);
            float b = left+(right-left)*(x-u);
            return a+(b-a)*(z-v);
        }

        void Stamp(Point p,double radius,bool restore)
        {
            if (!(radius > 0)) return;
            float cx = (float)p.x*Density + (Size-1)*.5f, cz = (float)p.z*Density + (Size-1)*.5f;
            float r = (float)radius*Density;
            int x0 = Max(0,CeilToInt(cx-r)), x1 = Min(Size-1,FloorToInt(cx+r));
            int z0 = Max(0,CeilToInt(cz-r)), z1 = Min(Size-1,FloorToInt(cz+r));
            float invArea = 1/(r*r), coarse = 1/(.37f*r), fine = 1/(.115f*r);
            Pixels ??= new byte[Size*Size];
            bool changed = false;
            for (int z=z0;z<=z1;z++)
            {
                float dz = z-cz, span = r*r-dz*dz;
                for (int x=x0;x<=x1;x++)
                {
                    float dx = x-cx, inset = span-dx*dx;
                    if (inset < 0) continue;
                    int i = z*Size+x;
                    byte old = Pixels[i];
                    if (restore ? old == 0 : old == 255) continue;
                    byte value = restore ? (byte)0 : (byte)255;
                    float depth = inset*invArea;
                    if (!restore && depth < .72f)
                    {
                        // Break the rim into broad lobes, smaller notches and
                        // individual flecks. Even the smallest fire has a solid core.
                        float cut = .225f + .75f*Patch((x+.5f)*coarse,(z+.5f)*coarse)
                            + .57f*Patch((x+.5f)*fine,(z+.5f)*fine) + .29f*Grain(x,z);
                        value = (byte)Clamp((depth-Clamp(cut,0,.545f))*(6*255),0,255);
                    }
                    if (restore || value > old)
                    {
                        Pixels[i] = value;
                        changed = true;
                    }
                }
            }
            if (changed) Revision++;
        }
    }
}
