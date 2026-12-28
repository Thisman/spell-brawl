using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using static SpellBrawl.Editor.VisualPrefabBuilder;

namespace SpellBrawl.Editor
{
    // Baked once in the editor. Each layer is a single shared mesh, including
    // all trees, trunks and rocks. Nothing is spawned or randomized during play.
    internal sealed class AlpineLandscape
    {
        const float Turn = 2 * PI;
        readonly System.Random random = new(34671);
        readonly List<Vector3> vertices = new();
        readonly List<Color32> colors = new();
        readonly List<int> indices = new();
        static readonly Vector3 Sun = new Vector3(-.72f,.81f,-.41f).normalized;

        public static void Attach(Transform horizon)
        {
            var builder = new AlpineLandscape();
            builder.Peaks();
            builder.Place(horizon,"Peaks");
            builder.Woods();
            builder.Place(horizon,"Forest");
        }

        void Place(Transform parent, string name)
        {
            var mesh = new Mesh();
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices,0);
            var part = new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
            part.transform.SetParent(parent,false);
            part.GetComponent<MeshFilter>().sharedMesh = SaveMesh(mesh,"Environment/Common/"+name);
            var renderer = part.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = parent.GetComponent<MeshRenderer>().sharedMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            vertices.Clear();
            indices.Clear();
            colors.Clear();
        }

        float Range(float min,float max) => Lerp(min,max,(float)random.NextDouble());
        static Vector3 Radial(float a) => new Vector3(Sin(a),0,Cos(a));

        // Rings run clockwise when viewed from above. Colour each facet once.
        // Alpha zero identifies the new, display-space palette in Skyline.
        void Face(Vector3 a,Vector3 b,Vector3 c,int tint,float scale=1)
        {
            Vector3 normal = Vector3.Cross(b-a,c-a).normalized;
            float sun = Vector3.Dot(normal,Sun);
            float light = scale * (.81f + .27f*sun + .04f*normal.y);
            byte Channel(int component,float cast) => (byte)Clamp((component & 255)*light*cast,0,255);
            var col = new Color32(Channel(tint>>16,1+.12f*sun),Channel(tint>>8,1),Channel(tint,1-.10f*sun),0);
            void Vertex(Vector3 p)
            {
                indices.Add(vertices.Count);
                vertices.Add(p);
                colors.Add(col);
            }
            Vertex(a);
            Vertex(b);
            Vertex(c);
        }

        void Band(Vector3[] bottom,Vector3[] top,int color)
        {
            for (int i=0;i<bottom.Length;i++)
            {
                int j = (i+1)%bottom.Length;
                Face(bottom[i],bottom[j],top[i],color);
                Face(bottom[j],top[j],top[i],color);
            }
        }

        void Cap(Vector3[] ring,Vector3 tip,int color)
        {
            for (int i=0;i<ring.Length;i++) Face(ring[i],ring[(i+1)%ring.Length],tip,color);
        }

        void Peaks()
        {
            // Overlapping massifs, with a broken snow line below the narrow crest.
            for (int i=0;i<34;i++)
            {
                float a = Turn * (i+Range(-.26f,.26f))/34;
                bool high = i%3==0 || i%7==3;
                float h = high ? Range(16,25) : Range(9,15);
                float width = Range(14,24);
                Vector3 foot = Radial(a)*Range(88,113);
                Vector3 summit = foot + Radial(a+1.57f)*Range(-6,6) + Vector3.up*h;
                var bottom = new Vector3[9];
                var crag = new Vector3[9];
                var snow = new Vector3[9];
                var crest = new Vector3[9];
                for (int k=0;k<bottom.Length;k++)
                {
                    Vector3 rib = Radial(a+Turn*k/bottom.Length) * width * Range(.70f,1.3f);
                    bottom[k] = foot + rib*1.6f - Vector3.up*8;
                    crag[k] = Vector3.Lerp(foot,summit,Range(.15f,.4f)) + rib*.72f;
                    snow[k] = Vector3.Lerp(foot,summit,k%2==0?Range(.42f,.65f):Range(.72f,.87f)) + rib*.34f;
                    crest[k] = summit + rib*Range(.045f,.17f) - Vector3.up*Range(.1f,2.1f);
                }
                Band(bottom,crag,0x405479);
                Band(crag,snow,high ? 0x7482a6 : 0x566796);
                Band(snow,crest,high ? 0xd5edfa : 0x99b3ce);
                Cap(crest,summit,high ? 0xfff5dc : 0xb9cede);
            }
        }

        Vector3[] Ring(Vector3 center,float angle,float radius,int sides,float roughness)
        {
            var ring = new Vector3[sides];
            for (int i=0;i<sides;i++)
                ring[i] = center + Radial(angle+Turn*i/sides)*radius*Range(1-roughness,1+roughness);
            return ring;
        }

        void Fir(Vector3 root,float height,int shade)
        {
            float angle = Range(0,Turn), width = height*Range(.16f,.245f);
            Vector3 up = Vector3.up*height;
            var trunk = Ring(root,angle,height*.041f,5,0);
            Cap(trunk,root+up*.82f,0x67423b);
            Vector3 lean = Radial(angle)*width*Range(0,.35f);
            for (int level=0;level<3;level++)
            {
                float y = .19f+level*.205f;
                Vector3 basePoint = root+up*y+lean*y;
                var skirt = Ring(basePoint,angle+level*.5f,width*(1-.18f*level),7,.18f);
                for (int k=0;k<skirt.Length;k++)
                    skirt[k] += up*Range(-.045f,.045f);
                Cap(skirt,root+(up+lean)*(level==2 ? 1 : y+.46f),shade+level*0x0d1105);
            }
        }

        void Boulder(Vector3 p,float width,float height,int color)
        {
            float a = Range(0,Turn);
            var baseRing = Ring(p,a,width,6,.22f);
            var shoulder = Ring(p+Vector3.up*(.68f*height),a+.28f,.8f*width,6,.24f);
            Band(baseRing,shoulder,color);
            Cap(shoulder,p+Vector3.up*height+Radial(a)*.35f*width,color);
        }

        void Birch(Vector3 root,float height)
        {
            var trunk = Ring(root,0,.052f*height,6,.07f);
            Cap(trunk,root+Vector3.up*height,0xb49268);
            var p = root+Vector3.up*(.47f*height);
            int amber = random.Next(2)==0 ? 0xe9a040 : 0xd4bf48;
            Boulder(p,.28f*height,.53f*height,amber);
            Boulder(p+Radial(Range(0,Turn))*.25f*height-Vector3.up*.12f*height,
                .20f*height,.35f*height,0xc9792d);
        }

        void Woods()
        {
            // Stepped outcrops support groups of trees at different elevations.
            // Keep the entire belt beyond the lava and the traversable bridges.
            int[] greens = { 0x155051,0x1c634f,0x2d7950,0x497e40,0x23575a };
            for (int i=0;i<76;i++)
            {
                float a = Turn*(i+Range(-.18f,.18f))/76;
                float width = Range(3.2f,6.1f);
                float y = 1.65f + 1.35f*Sin(7*a+.5f)+Range(-.7f,1.3f);
                Vector3 center = Radial(a)*Range(43,51)+Vector3.up*y;
                var rim = Ring(center,a,width,8,.16f);
                var edge = new Vector3[8];
                var foot = new Vector3[8];
                for (int k=0;k<rim.Length;k++)
                {
                    rim[k] += Vector3.up*Range(-.38f,.38f);
                    edge[k] = rim[k]-Vector3.up*Range(.25f,.56f);
                    foot[k] = center+(rim[k]-center)*Range(.9f,1.38f)-Vector3.up*9;
                }
                Band(foot,edge,0x535363);
                Band(edge,rim,0x739045);
                Cap(rim,center+Vector3.up*.15f,0x8caa4c);
                // Leave gaps for the old pennants, crystal and watchtowers.
                int count = i%6==0 ? 2 : random.Next(3,7);
                for (int k=0;k<count;k++)
                {
                    Vector3 root = center+Radial(a+Turn*k/count)*width*Range(.2f,.69f) - Vector3.up*.35f;
                    float h = k==0 ? Range(5.2f,9f) : Range(2.6f,6.3f);
                    if (k==1 && i%4==1) Birch(root,h);
                    else Fir(root,h,greens[random.Next(greens.Length)]);
                }
                for (int k=0;k<3;k++)
                {
                    var rock = center+Radial(a+PI+Range(-.7f,.7f))*width*.9f-Vector3.up*Range(.8f,1.9f);
                    Boulder(rock,Range(.9f,2.4f),Range(1.7f,3.8f),k==0 ? 0x686477 : 0x797581);
                }
            }
        }
    }
}
