using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;
using static System.Math;

namespace SpellBrawl
{
    // One dynamic mesh per render pass, with all facing, ribbon expansion and
    // ground projection in the shader. No GameObject or material per particle.
    public sealed partial class SpellView : MonoBehaviour
    {
        const int Horizon = 0, Meteor = 1, Fire = 2, Star = 3, Flash = 4, Heal = 5, Shape = 6, Boulder = 7;
        const int Block = 0, Ball = 1, Bubble = 2, Ring = 3, Arc = 4, Shard = 5;
        const double Tau = 2*PI, Fps = 15;
        const string White = "#fffce1", Dark = "#251442", Gold = "#ffd158", Cyan = "#94faff";
        readonly Dictionary<string,Color> colors = new Dictionary<string,Color>();
        [SerializeField] internal Texture2D sheet;
        [SerializeField] internal Shader shader;
        [SerializeField] internal ProjectileView[] projectiles;

        readonly Dictionary<string,ProjectileView> templates = new();
        Texture2D statusSheet;
        Color projectileTint = Color.white;
        Batch patch, ribbon, halo, pixel, conditions;
        Camera view;
        bool aimVisible, aimLocked;
        Vector3 aim;

        public static SpellView Create(Camera camera)
        {
            var fx = Instantiate(Resources.Load<SpellView>("Visuals/SpellView"));
            fx.view = camera;
            foreach (var projectile in fx.projectiles)
                fx.templates.Add(projectile.kind,projectile);
            var shader = fx.shader;
            // The original three aim rings did not consume the 256 spell decals.
            fx.patch = new Batch(fx.transform, shader, "Decals", 256, 4, 0, 3);
            fx.ribbon = new Batch(fx.transform, shader, "Ribbons", 1024, 6, 1);
            fx.halo = new Batch(fx.transform, shader, "Halos", 512, 9, 2);
            fx.pixel = new Batch(fx.transform, shader, "Sprites", 4096, 10, 3);
            fx.pixel.material.SetTexture("_Sheet", fx.sheet);
            fx.pixel.material.SetVector("_Cells",new Vector4(Frames,Rows,0,0));
            fx.conditions = new Batch(fx.transform, shader, "Conditions", 1024, 11, 4);
            fx.statusSheet = StatusSprites.Create();
            fx.conditions.material.SetTexture("_Sheet",fx.statusSheet);
            fx.conditions.material.SetVector("_Cells",new Vector4(StatusSprites.Columns,StatusSprites.Rows,0,0));
            return fx;
        }

#if UNITY_EDITOR
        internal void PreviewShot(ProjectileView style, ShotState shot, float time)
        {
            clock = time;
            projectileTint = style.tint;
            DrawShot(shot,style);
            projectileTint = Color.white;
            patch.Flush();
            ribbon.Flush();
            halo.Flush();
            pixel.Flush();
        }
#endif

        public void Reticle(bool active, Vector3 position, bool locked)
        {
            aimVisible = active;
            aim = position;
            aimLocked = locked;
        }

        static void Release(UnityEngine.Object resource)
        {
            if (Application.isPlaying) Destroy(resource);
            else DestroyImmediate(resource);
        }

        void OnDestroy()
        {
            if (statusSheet != null) Release(statusSheet);
            conditions?.Dispose();
            patch?.Dispose();
            ribbon?.Dispose();
            halo?.Dispose();
            pixel?.Dispose();
        }

        [StructLayout(LayoutKind.Sequential)]
        struct Vertex
        {
            public Vector3 position;
            public Color color;
            public Vector4 uv, pattern;
        }

        sealed class Batch
        {
            public readonly Material material;
            readonly Vertex[] vertices;
            readonly Mesh mesh;
            readonly MeshRenderer renderer;
            readonly int limit;
            int used, reserved;
            static readonly Bounds Bounds = new Bounds(Vector3.zero,Vector3.one*1024);

            public Batch(Transform parent, Shader shader, string name, int capacity, int order, int type, int extra=0)
            {
                var go = new GameObject(name);
                go.transform.SetParent(parent,false);
                material = new Material(shader) {renderQueue = 3000 + order};
                material.SetFloat("_Type",type);
                if (type == 2)
                {
                    material.SetFloat("_Dest",(float)BlendMode.One);
                    material.SetFloat("_SourceAlpha",(float)BlendMode.SrcAlpha);
                }
                limit = capacity*4;
                capacity += extra;
                vertices = new Vertex[capacity*4];
                var triangles = new int[capacity*6];
                for (int i=0; i<capacity; i++)
                {
                    int j=i*4, t=i*6;
                    triangles[t]=j; triangles[t+1]=j+1; triangles[t+2]=j+2;
                    triangles[t+3]=j+2; triangles[t+4]=j+1; triangles[t+5]=j+3;
                }
                mesh = new Mesh {name = name};
                mesh.MarkDynamic();
                mesh.SetVertexBufferParams(vertices.Length,
                    new VertexAttributeDescriptor(VertexAttribute.Position,VertexAttributeFormat.Float32,3),
                    new VertexAttributeDescriptor(VertexAttribute.Color,VertexAttributeFormat.Float32,4),
                    new VertexAttributeDescriptor(VertexAttribute.TexCoord0,VertexAttributeFormat.Float32,4),
                    new VertexAttributeDescriptor(VertexAttribute.TexCoord1,VertexAttributeFormat.Float32,4));
                mesh.SetIndices(triangles,MeshTopology.Triangles,0,false);
                mesh.bounds = Bounds;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.enabled = false;
            }

            public void Add(double x,double y,double z,double sx,double sy,Color color,double alpha,double p=0,double q=0,double r=0,double s=0)
            {
                if (used >= limit+reserved || alpha <= .001) return;
                color.a = (float)alpha;
                var v = new Vertex
                {
                    position = new Vector3((float)x,(float)y,(float)-z),
                    color = color,
                    pattern = new Vector4((float)p,(float)q,(float)r,(float)s)
                };
                for (int i=0; i<4; i++)
                {
                    v.uv = new Vector4(i%2, i/2, (float)sx,(float)sy);
                    vertices[used++] = v;
                }
            }

            public void ReserveAimRings() => reserved = vertices.Length-limit;

            public void Flush()
            {
                reserved = 0;
                renderer.enabled = used > 0;
                if (used == 0) return;
                const MeshUpdateFlags flags = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;
                mesh.SetVertexBufferData(vertices, 0, 0, used, 0, flags);
                mesh.SetSubMesh(0, new SubMeshDescriptor(0, used/4*6) { vertexCount=used, bounds=Bounds }, flags);
                used = 0;
            }

            public void Dispose()
            {
                Release(material);
                Release(mesh);
            }
        }

        Color Tint(string value)
        {
            if (value == null) return projectileTint;
            if (colors.TryGetValue(value,out var color)) return color * projectileTint;
            if (!ColorUtility.TryParseHtmlString(value,out color)) color = Color.white;
            // Decode once, in the same space as the sRGB atlas. Multiplication
            // by the tint happens before the final display conversion.
            static float Linear(float c) => (float)(c < .04045 ? c*.0773993808 :
                Pow(c*.9478672986+.0521327014,2.4));
            colors[value] = new Color(Linear(color.r),Linear(color.g),Linear(color.b),color.a);
            return colors[value] * projectileTint;
        }

        void Sprite(int row, double frame, double x,double y,double z, double w,double h, double alpha, string tint=null)
        {
            if (w<=0 || h<=0) return;
            pixel.Add(x,y,z,w*.5,h*.5,Tint(tint),alpha,frame%Frames,row);
        }

        void Ground(double x,double y,double z,double radius,string tint,double alpha,double width=.06,double fill=0,double dashes=0,double phase=0)
        {
            patch.Add(x,y,z,radius,radius,Tint(tint),alpha,Min(.9,width),fill,dashes,phase);
        }

        void Glow(double x,double y,double z,double radius,string tint,double alpha) =>
            halo.Add(x,y,z,radius,radius,Tint(tint),alpha);

        void Line(double x,double y,double z,double ex,double ey,double ez,double width,string tint,double alpha=1,bool taper=false) =>
            ribbon.Add(x,y,z,width,1,Tint(tint),alpha,ex,ey,-ez,taper ? .34 : 1);

        void Mote(double x,double y,double z,double size,string tint,double alpha) =>
            Sprite(Shape,Block,x,y,z,size,size,alpha,tint);

        sealed class Art
        {
            public readonly int start, count, size;
            public Art(int start,int count,int size) { this.start=start; this.count=count; this.size=size; }
        }

        void Clip(Art art,double index,double x,double y,double z,double size,double alpha=1)
        {
            int cell = art.start + Min(art.count-1, Max(0,(int)Floor(index)));
            double side = size*Tile/art.size;
            Sprite(Rows-1-cell/Frames,cell%Frames,x,y,z,side,side,alpha);
        }

        void AimRings()
        {
            if (!aimVisible) return;
            patch.ReserveAimRings();
            Ground(aim.x,.045,-aim.z,.73,"#211144",.91,.22/.73,0,-5);
            Ground(aim.x,.054,-aim.z,.735,aimLocked ? "#ff4a42" : "#ffffdf",.91,.11/.735,0,-5);
            patch.Add(aim.x,.063,-aim.z,.21,.21,Tint("#ffffda"),.91,.2/.21,0,-5);
        }
    }
}
