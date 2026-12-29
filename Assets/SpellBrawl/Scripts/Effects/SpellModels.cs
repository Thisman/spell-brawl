using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpellBrawl
{
    public sealed partial class SpellView
    {
        // All solid projectiles, including every individual chain link, share one draw.
        // The shader derives flat normals so neighbours can share their edge vertices.
        sealed class ModelBatch
        {
            readonly List<Vector3> positions = new(3072);
            readonly List<Color> colors = new(3072);
            readonly List<int> indices = new(18432);
            readonly Mesh mesh;
            readonly Material material;
            readonly MeshRenderer renderer;
            public int Count => positions.Count;

            public ModelBatch(Transform parent)
            {
                var go = new GameObject("Spell models") { layer = parent.gameObject.layer };
                go.transform.SetParent(parent,false);
                mesh = new Mesh { name = go.name, indexFormat = IndexFormat.UInt32 };
                mesh.MarkDynamic();
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                material = new Material(Resources.Load<Shader>("BrawlFX/SpellModels"));
                renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.enabled = false;
            }

            public int Point(Vector3 position, Color color)
            {
                positions.Add(position);
                colors.Add(color);
                return positions.Count-1;
            }

            public void Face(int a, int b, int c)
            {
                indices.Add(a);
                indices.Add(b);
                indices.Add(c);
            }

            public void JoinSections(int current, int next)
            {
                for (int j=0; j<4; j++)
                {
                    int k = (j+1)%4;
                    Face(current+j,next+j,current+k);
                    Face(current+k,next+j,next+k);
                }
            }

            public void Flush()
            {
                if (indices.Count == 0 && !renderer.enabled) return;
                mesh.Clear();
                renderer.enabled = indices.Count != 0;
                if (!renderer.enabled) return;
                mesh.SetVertices(positions);
                mesh.SetColors(colors);
                mesh.SetTriangles(indices,0);
                positions.Clear();
                colors.Clear();
                indices.Clear();
            }

            public void Clear()
            {
                positions.Clear();
                colors.Clear();
                indices.Clear();
                renderer.enabled = false;
                mesh.Clear();
            }

            public void Dispose()
            {
                Release(material);
                Release(mesh);
            }
        }

        ModelBatch modelBatch;
        ModelBatch Models => modelBatch ??= new ModelBatch(transform);
        void FlushModels() => modelBatch?.Flush();
        void ClearModels() => modelBatch?.Clear();
        void DisposeModels() => modelBatch?.Dispose();

        static Vector3 Axis(Vector3 direction) =>
            direction.sqrMagnitude > .000001f ? direction.normalized : Vector3.forward;

        static Vector3 Across(Vector3 axis) =>
            Vector3.Cross(Mathf.Abs(axis.y) < .99f ? Vector3.up : Vector3.forward,axis).normalized;

        // Each section has four corners: outside, upper ridge, inside and lower ridge.
        void Link(Vector3 center, Vector3 u, Vector3 v, float width, float height, float wire,
            int sides, Color enamel, Color ridge)
        {
            var batch = Models;
            int first = batch.Count;
            Vector3 depth = Vector3.Cross(u,v)*wire;
            for (int i=0; i<sides; i++)
            {
                float a = i*(2*Mathf.PI/sides);
                Vector3 x = u*Mathf.Cos(a), y = v*Mathf.Sin(a);
                Vector3 at = center+x*width+y*height, rim = (x+y)*wire;
                batch.Point(at+rim,enamel);
                batch.Point(at+depth,ridge);
                batch.Point(at-rim,enamel*.64f);
                batch.Point(at-depth,ridge);
                batch.JoinSections(first+i*4,first+(i+1)%sides*4);
            }
        }

        void Chain(Vector3 from, Vector3 to, bool tether=false)
        {
            Vector3 delta = to-from;
            float length = delta.magnitude;
            if (length < .01f) return;
            int links = Mathf.Clamp(Mathf.CeilToInt(length/.34f),1,144);
            float pitch = length/links;
            float gauge = Mathf.Min(.34f,pitch);
            Vector3 axis = delta/length, side = Across(axis), up = Vector3.Cross(axis,side);
            Color enamel = Tint(tether ? "#9752e3" : "#858585");
            Color ridge = Tint(tether ? "#e5baff" : "#dedede");
            for (int i=0; i<links; i++)
                Link(from+axis*((i+.5f)*pitch),axis,i%2==0 ? side : up,
                    pitch*.64f,gauge*.32f,gauge*.106f,10,enamel,ridge);
        }

        // A voxel silhouette on a 9 cm grid. Keep the horn across the view
        // and use a solid colour per block, even on the smallest highlights.
        void Anvil(Vector3 foot)
        {
            var batch = Models;
            const float unit = .09f;
            Vector3 right = Quaternion.AngleAxis(-14,Vector3.up) *
                Axis(Vector3.ProjectOnPlane(view.transform.right,Vector3.up));
            Vector3 depth = Vector3.Cross(right,Vector3.up);
            void BlockAt(int left,int bottom,int width,int height,int halfDepth,Color color)
            {
                Vector3 p = foot + unit*(left*right+bottom*Vector3.up);
                Vector3 x = right*(unit*width), y = Vector3.up*(unit*height), z = depth*(unit*halfDepth);
                int n = batch.Point(p-z,color);
                batch.Point(p+x-z,color);
                batch.Point(p+x+z,color);
                batch.Point(p+z,color);
                batch.Point(p+y-z,color);
                batch.Point(p+y+x-z,color);
                batch.Point(p+y+x+z,color);
                batch.Point(p+y+z,color);
                batch.JoinSections(n,n+4);
                batch.Face(n,n+1,n+2);
                batch.Face(n,n+2,n+3);
                batch.Face(n+4,n+6,n+5);
                batch.Face(n+4,n+7,n+6);
            }
            Color dark=Tint("#343152"), iron=Tint("#586183"), steel=Tint("#909ac5");
            Color silver=Tint("#cbdef6"), glint=Tint("#fffdf2");
            // Foot, shoulder and brass collar.
            BlockAt(-6,0,14,2,4,dark);
            BlockAt(-6,2,14,1,4,steel);
            BlockAt(-4,3,10,1,3,iron);
            BlockAt(-3,4,8,1,2,dark);
            BlockAt(-4,5,10,1,3,Tint("#e18a38"));
            BlockAt(-4,6,10,1,3,Tint("#ffe47a"));
            BlockAt(-3,7,8,1,2,iron);
            BlockAt(-5,8,12,1,3,iron);
            BlockAt(-6,9,16,1,3,dark);
            // Square heel and stepped horn.
            BlockAt(-6,10,17,2,3,iron);
            BlockAt(-6,12,17,1,3,silver);
            BlockAt(-9,9,3,3,2,steel);
            BlockAt(-12,10,3,2,1,silver);
            BlockAt(-14,11,2,1,1,glint);
            BlockAt(-4,13,4,1,2,glint);
            BlockAt(1,13,1,1,2,glint);
        }

        void Hook(Vector3 center, Vector3 direction, float radius, Vector3? source)
        {
            if (radius <= 0) return;
            // Orient the eye towards the chain. Tilt the hook slightly to show
            // its bevels while keeping the open throat readable at any yaw.
            Transform camera = view.transform;
            Vector3 normal = (camera.forward+Axis(direction)*.2f).normalized;
            Vector3 back = source.HasValue ? source.Value-center : -direction;
            Vector3 side = Vector3.Cross(back,normal);
            side = side.sqrMagnitude<.00001f ? camera.right : side.normalized;
            Vector3 up = Vector3.Cross(normal,side).normalized;

            // Outline coordinates on the 48px hook card. The centre of the
            // gold eye is at (26,10), with the steel bend below it.
            float unit = radius/17;
            Vector3 Point(float x, float y) => center+unit*((x-26)*side+(24-y)*up);
            Vector3 eye = Point(26,10);
            if (source.HasValue) Chain(source.Value,eye);
            Link(eye,side,up,6.45f*unit,6.45f*unit,2.45f*unit,16,Tint("#ffd757"),Tint("#ffffe1"));

            var batch = Models;
            Color steel = Tint("#a89dc7"), shadow = Tint("#796ea2"), glint = Tint("#fffbf4");
            // Sweep a diamond section along the J, then flare it into the ferrule.
            int first = batch.Count;
            void Section(float x, float y, float dx, float dy, float depth)
            {
                Vector3 p = Point(x,y), edge = (side*dx+up*dy)*unit;
                Vector3 bevel = normal*(depth*unit);
                int n = batch.Point(p+edge,shadow);
                batch.Point(p+bevel,steel);
                batch.Point(p-edge,steel);
                batch.Point(p-bevel,glint);
                if (n>first) batch.JoinSections(n-4,n);
            }
            Section(11,24,-3.1f,.5f,2.8f);
            Section(12,30,-3.3f,-.8f,3);
            Section(14.5f,34.5f,-2.4f,-2.1f,3);
            Section(19,38,-1.2f,-3,3);
            Section(24,39,0,-3.2f,3);
            Section(30,37.8f,1.35f,-3,3);
            Section(34,34.5f,2.6f,-2,3);
            Section(36,30,3.2f,-.6f,3);
            Section(36,27,3.2f,.85f,3);
            Section(32,20,2.8f,1.5f,3);
            shadow=Tint("#cb5d2b");
            steel=Tint("#ffd757");
            glint=Tint("#fff39a");
            Section(31,19.5f,7.5f,4,3.6f);
            Section(29,15.7f,7.5f,4,3.6f);
            int end = batch.Count-4;
            batch.Face(first,first+1,first+2);
            batch.Face(first,first+2,first+3);
            batch.Face(end,end+2,end+1);
            batch.Face(end,end+3,end+2);

            // A broad, notched point with a raised ridge on both faces.
            int point = batch.Point(Point(10.5f,13),Tint("#fffbf4"));
            int outer = batch.Point(Point(4,30),Tint("#a89dc7"));
            int inner = batch.Point(Point(21,27),Tint("#796ea2"));
            int front = batch.Point(Point(11.5f,25)-normal*(3.4f*unit),Tint("#d4d8ec"));
            int rear = batch.Point(Point(11.5f,25)+normal*(3.4f*unit),Tint("#a89dc7"));
            batch.Face(point,front,outer);
            batch.Face(point,inner,front);
            batch.Face(point,outer,rear);
            batch.Face(point,rear,inner);
            batch.Face(outer,front,rear);
            batch.Face(inner,rear,front);
        }

        void RollingRock(Vector3 center, Vector3 direction, float radius, float distance)
        {
            if (radius <= 0) return;
            var batch = Models;
            var roll = Quaternion.AngleAxis(distance/radius*Mathf.Rad2Deg,Across(Axis(direction)));
            Vector3 pole = roll*Vector3.up*radius;
            Color clay = Tint("#b76d57"), iron = Tint("#854851"), sand = Tint("#dba078");
            int top = batch.Point(center+pole,sand), bottom = batch.Point(center-pole,iron);
            const int sides = 9;
            // Stagger the latitudes and break the symmetry of the silhouette.
            for (int row=0; row<3; row++)
            {
                float h = (1-row)*.67f;
                int first = batch.Count;
                for (int i=0; i<sides; i++)
                {
                    float a = (i+row*.5f)*(2*Mathf.PI/sides);
                    float r = (row==1 ? .97f : .71f)+.06f*Mathf.Sin(i*13.9f+row*3.4f);
                    var p = new Vector3(r*Mathf.Cos(a),h+.06f*Mathf.Cos(i*4.8f+row),-r*Mathf.Sin(a));
                    int current = batch.Point(center+roll*p*radius,((i+row*2)%5) switch
                    {
                        0 => iron, 1 => sand, _ => clay
                    });
                    int next = first+(i+1)%sides;
                    if (row==0) batch.Face(top,current,next);
                    else
                    {
                        batch.Face(current-sides,current,next-sides);
                        batch.Face(next-sides,current,next);
                    }
                    if (row==2) batch.Face(bottom,next,current);
                }
            }
        }

        void GoldStar(Vector3 center, float radius, float radians)
        {
            if (radius <= 0) return;
            var batch = Models;
            Transform camera = view.transform;
            Vector3 x = camera.right*radius, y = camera.up*radius, z = camera.forward*radius;
            Color gold = Tint("#ffcf27"), amber = Tint("#f68012");
            int front = batch.Point(center-z*.43f,Tint("#ffffde"));
            int back = batch.Point(center+z*.22f,amber);
            int first = batch.Count;
            for (int i=0; i<10; i++)
            {
                float a = radians+i*(Mathf.PI/5);
                bool tip = i%2==0;
                Vector3 ray = x*Mathf.Sin(a)+y*Mathf.Cos(a);
                int current = batch.Point(center+ray*(tip ? 1 : .45f),tip ? gold : amber);
                int next = first+(i+1)%10;
                batch.Face(front,current,next);
                batch.Face(back,next,current);
            }
        }

        void Icicle(Vector3 center, Vector3 direction, float length)
        {
            if (length <= 0) return;
            var batch = Models;
            Vector3 axis = Axis(direction), x = Across(axis), y = Vector3.Cross(axis,x);
            int tip = batch.Point(center+axis*(length*.5f),Tint("#f0ffff"));
            int tail = batch.Point(center-axis*(length*.5f),Tint("#53c8ff"));
            Color frost = Tint("#91f5ff"), blue = Tint("#2181f5");
            int first = batch.Count;
            for (int i=0; i<6; i++)
            {
                float a = i*(Mathf.PI/3);
                Vector3 ray = x*Mathf.Cos(a)+y*Mathf.Sin(a);
                int current = batch.Point(center+(ray*.13f-axis*.32f)*length,i%2==0 ? frost : blue);
                int next = first+(i+1)%6;
                batch.Face(tip,current,next);
                batch.Face(tail,next,current);
            }
        }
    }
}
