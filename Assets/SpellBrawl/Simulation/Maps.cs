using System;
using static System.Math;

namespace SpellBrawl
{
    // Geometry shared by movement, abilities, projectiles and bot navigation.
    public static class Maps
    {
        public const string Default = "arena";
        public static readonly (double x, double z, double r, double h)[] pillars =
        {
            (-10,-2.8,1.1,4.7), (-10,2.8,1.1,4.7), (-2.8,-10,1.1,4.7), (2.8,-10,1.1,4.7),
            (10,-2.8,1.1,4.7), (10,2.8,1.1,4.7), (-2.8,10,1.1,4.7), (2.8,10,1.1,4.7),
            (-7,-7,1.4,2.8), (-7,7,1.4,2.8), (7,-7,1.4,2.8), (7,7,1.4,2.8)
        };

        // Scale first, as in Math.hypot in the web simulation.
        public static double Hypot(double x, double z)
        {
            double hi = Max(Abs(x), Abs(z));
            if (hi == 0) return 0;
            double lo = Min(Abs(x), Abs(z)) / hi;
            return Sqrt(1 + lo * lo) * hi;
        }

        public static double IslandDistance(double x, double z)
        {
            double u = Max(Abs(x), Abs(z)), v = Min(Abs(x), Abs(z));
            return Min(Sqrt(u*u + v*v) - 12,
                Min(Sqrt((u-19.5)*(u-19.5) + v*v) - 4.5, Max(Max(11-u, u-16), v-2)));
        }

        static readonly int[] Banks = { 0, 2, 1, 3 };
        public static (double x, double z) IslandSpawn(int i, int n, int team)
        {
            int bank = team == 0 ? Banks[i%4] : team == 1 ? 0 : 2;
            int count = team != 0 ? n : (n-i%4+3)/4;
            int seat = team != 0 ? i : i/4;
            double angle = bank*PI*.5 + PI*2*seat/count, spread = count == 1 ? 0 : 2.75;
            return (Sin(bank*PI*.5)*19.5 - Sin(angle)*spread,
                    Cos(bank*PI*.5)*19.5 - Cos(angle)*spread);
        }

        public static double WallRange(Point p, double ax, double az, double range, double padding = 0)
        {
            foreach (var wall in pillars)
            {
                if (p.y > wall.h) continue;
                double x = wall.x-p.x, z = wall.z-p.z, along = ax*x + az*z;
                if (along <= 0) continue;
                double across = az*x - ax*z;
                double disc = (wall.r+padding)*(wall.r+padding) - across*across;
                if (disc > 0) range = Min(range, Max(0, along-Sqrt(disc)));
            }
            return range;
        }

        public static void ResolvePillars(Player p)
        {
            foreach (var wall in pillars)
            {
                if (p.y > wall.h) continue;
                double x = p.x-wall.x, z = p.z-wall.z, r = wall.r+.53;
                if (x*x + z*z >= r*r) continue;
                double len = Hypot(x,z), nx = len == 0 ? 1 : x/len, nz = len == 0 ? 0 : z/len;
                p.x = wall.x + r*nx;
                p.z = wall.z + r*nz;
                // Remove only the component into the wall, separately for walking and pushes.
                void Slide(ref double vx, ref double vz)
                {
                    double into = Min(0, nx*vx + nz*vz);
                    vx -= into*nx;
                    vz -= into*nz;
                }
                Slide(ref p.walkX, ref p.walkZ);
                Slide(ref p.pushX, ref p.pushZ);
            }
        }

        public static (double x, double z) SteerMap(string map, Player p, double x, double z, int turn)
        {
            if (map == "isles")
            {
                bool vertical = Abs(p.z) > Abs(p.x);
                double u = vertical ? p.z : p.x, v = vertical ? p.x : p.z;
                if (Hypot(u,v) > 10.25)
                {
                    double offset = Max(-1, Min(1, -v*.85));
                    double forward = -Sign(u) * (Abs(v)>1.1 && Abs(u)>16 ? .18 : 1);
                    return vertical ? (offset, forward) : (forward, offset);
                }
            }
            if (map == "ruins")
            {
                double len = Hypot(x,z);
                if (len > .1 && WallRange(p,x/len,z/len,3.8,.72) < 3.8)
                {
                    double a = WallRange(p,z/len,-x/len,4,.72), b = WallRange(p,-z/len,x/len,4,.72);
                    int side = a == b ? turn : a > b ? 1 : -1;
                    return (z*side+x*.12, -x*side+z*.12);
                }
            }
            return (x,z);
        }
    }
}
