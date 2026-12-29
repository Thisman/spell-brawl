using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace SpellBrawl
{
    // Built on the first transformation only. One rig and a strip of flat
    // swatches let the ordinary hero shader draw fleece, skin and accessories.
    internal sealed class SheepModel
    {
        internal const float HeightRatio = .65f;
        const int Body = 0, Head = 1, Tail = 2, Legs = 3;
        const int Wool = 0, Cream = 1, Shade = 2, Face = 3, Ink = 4, Pink = 5, White = 6, Gold = 7, Scarf = 8;
        readonly Transform[] bones = new Transform[7];
        readonly Mesh mesh;
        int palette = -1;
        internal readonly SkinnedMeshRenderer Surface;
        internal readonly Texture2D Paint;
        internal bool Visible => Surface.gameObject.activeSelf;

        internal SheepModel(Transform parent)
        {
            var root = new GameObject("Sheep") { layer = parent.gameObject.layer };
            root.transform.SetParent(parent,false);
            var bind = new Matrix4x4[bones.Length];
            void Joint(int index, string name, float x, float y, float z)
            {
                var joint = bones[index] = new GameObject(name).transform;
                joint.SetParent(root.transform,false);
                joint.localPosition = new Vector3(x,y,z);
                bind[index] = joint.worldToLocalMatrix * root.transform.localToWorldMatrix;
            }
            Joint(Body,"Fleece",0,.89f,-.1f);
            Joint(Head,"Head",0,1.12f,.53f);
            Joint(Tail,"Tail",0,.95f,-.83f);
            for (int i=0; i<4; ++i)
                Joint(Legs+i,i<2 ? "Foreleg" : "Hindleg",i%2==0 ? -.29f : .29f,.58f,i<2 ? .34f : -.55f);

            mesh = Build(bind);
            Paint = new Texture2D(Scarf+1,1,TextureFormat.RGBA32,false) {
                name = "Sheep palette", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
            };
            Surface = root.AddComponent<SkinnedMeshRenderer>();
            Surface.sharedMesh = mesh;
            Surface.bones = bones;
            Surface.rootBone = root.transform;
            Surface.localBounds = new Bounds(Vector3.up,Vector3.one*3.4f);
            Surface.shadowCastingMode = ShadowCastingMode.Off;
            Surface.receiveShadows = false;
            Surface.lightProbeUsage = LightProbeUsage.Off;
            Surface.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        internal void Show(bool visible, int skin, float height)
        {
            Surface.gameObject.SetActive(visible);
            if (!visible) return;
            // The rig's origin lies on the soles, so the hooves stay on the ground.
            // Different heroes can share a palette but have different heights.
            Surface.transform.localScale = Vector3.one*(height/mesh.bounds.size.y);
            if (palette == skin) return;
            palette = skin;
            int scarf = skin switch {
                0 => 0x779933, 1 => 0x22bb99, 2 => 0xdd3344,
                3 => 0x4477ff, 4 => 0xff7722, _ => 0xaa55ff
            };
            Color32 Dye(int rgb) => new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
            Paint.SetPixels32(new[] {
                Dye(0xeeddbb), Dye(0xffeedd), Dye(0xbbaaaa), Dye(0x443344), Dye(0x110022),
                Dye(0xee8899), Dye(0xffffff), Dye(0xffbb33), Dye(scarf)
            });
            Paint.Apply();
        }

        internal void SetAppearance(Material material, MaterialPropertyBlock block)
        {
            Surface.sharedMaterial = material;
            block.SetTexture("_MainTex",Paint);
            // HeroSurface multiplies the local bind height by the world scale.
            block.SetFloat("_Height",mesh.bounds.size.y);
            Surface.SetPropertyBlock(block);
        }

        internal void Pose(float time, float speed, float air, bool dance)
        {
            float t = Floor(time*MageModel.PoseRate)/MageModel.PoseRate;
            bool running = speed>.1f || dance;
            float step = running ? Sin(t*4*PI) : 0;
            float bounce = Abs(step)*(dance ? .15f : .055f);
            float sway = dance ? 13*step : 0;
            bones[Body].SetLocalPositionAndRotation(new Vector3(0,.89f+bounce,-.1f),Quaternion.Euler(0,0,sway));
            bones[Head].SetLocalPositionAndRotation(new Vector3(0,1.12f+bounce,.53f),
                Quaternion.Euler(-6+4*Sin(3*t)-45*bounce,6*Sin(2*t),-sway));
            bones[Tail].localRotation = Quaternion.Euler(14*Sin(9*t),20*Sin(12*t),0);
            for (int i=0; i<4; ++i)
            {
                // Trot in diagonal pairs and tuck the hooves in mid-air.
                float swing = (i==0 || i==3 ? 1 : -1)*step;
                float angle = Lerp(31*swing,i<2 ? 42 : -38,air);
                bones[Legs+i].localRotation = Quaternion.Euler(angle,0,-sway);
            }
        }

        static Mesh Build(Matrix4x4[] bind)
        {
            var vertices = new List<Vector3>(2048);
            var uv = new List<Vector2>(2048);
            var weights = new List<BoneWeight>(2048);
            var triangles = new List<int>(12288);
            void Triangle(int a, int b, int c)
            {
                triangles.Add(a);
                triangles.Add(b);
                triangles.Add(c);
            }
            // Rounded tufts use the same eight-sided profile as the muzzle and hooves.
            void Tuft(int joint, int paint, float x, float y, float z, float rx, float ry, float rz, float roll=0)
            {
                const int sides = 8;
                int top = vertices.Count;
                var turn = Quaternion.Euler(0,0,roll);
                void Point(float a, float b, float c)
                {
                    vertices.Add(new Vector3(x,y,z)+turn*new Vector3(a*rx,b*ry,c*rz));
                    uv.Add(new Vector2((paint+.5f)/(Scarf+1),.5f));
                    weights.Add(new BoneWeight { boneIndex0=joint, weight0=1 });
                }
                Point(0,1,0);
                for (int row=0; row<3; ++row)
                {
                    float latitude = (1-row)*PI/4;
                    int first = vertices.Count;
                    for (int j=0; j<sides; ++j)
                    {
                        float a = j*(2*PI/sides);
                        Point(Cos(a)*Cos(latitude),Sin(latitude),Sin(a)*Cos(latitude));
                        int u = first+j, v = first+(j+1)%sides;
                        if (row==0) Triangle(top,v,u);
                        else
                        {
                            Triangle(u-sides,v-sides,u);
                            Triangle(v-sides,v,u);
                        }
                        if (row==2) Triangle(u,v,first+sides);
                    }
                }
                Point(0,-1,0);
            }

            Tuft(Body,Wool,0,.89f,-.1f,.56f,.54f,.8f);
            for (int row=-1; row<=1; ++row)
            {
                float z = row*.45f-.1f;
                Tuft(Body,Cream,0,1.28f-.08f*Abs(row),z,.37f,.26f,.36f);
                for (int s=-1; s<=1; s+=2)
                {
                    float side = s*(.4f-.065f*Abs(row));
                    Tuft(Body,Wool,side,1.05f,z,.29f,.33f,.34f);
                    Tuft(Body,Shade,side,.75f,z,.25f,.25f,.31f);
                }
            }
            Tuft(Tail,Cream,0,1,-1,.21f,.23f,.25f);
            for (int i=0; i<4; ++i)
            {
                float x = i%2==0 ? -.29f : .29f, z = i<2 ? .34f : -.55f;
                Tuft(Legs+i,Face,x,.37f,z,.105f,.32f,.11f);
                Tuft(Legs+i,Ink,x,.11f,z+.015f,.132f,.11f,.15f);
            }

            Tuft(Body,Scarf,0,1.02f,.49f,.565f,.22f,.415f);
            Tuft(Body,Gold,0,.82f,.88f,.13f,.15f,.12f);
            Tuft(Body,Ink,0,.72f,.91f,.055f,.065f,.055f);
            // A bow behind the neck keeps the scarf visible from the chase camera.
            Tuft(Body,Scarf,0,1.54f,.215f,.141f,.126f,.13f);
            Tuft(Head,Face,0,1.31f,.76f,.445f,.445f,.38f);
            Tuft(Head,Face,0,1.15f,1.02f,.32f,.22f,.212f);
            Tuft(Head,Pink,0,1.23f,1.225f,.096f,.059f,.045f);
            Tuft(Head,Ink,0,1.147f,1.232f,.018f,.064f,.015f);
            for (int s=-1; s<=1; s+=2)
            {
                Tuft(Body,Scarf,s*.244f,1.5f,.218f,.234f,.114f,.174f,13*s);
                Tuft(Body,Scarf,s*.431f,1.316f,.39f,.128f,.255f,.164f,24*s);
                Tuft(Head,Ink,s*.055f,1.098f,1.214f,.066f,.019f,.019f,14*s);
                Tuft(Head,Face,s*.52f,1.44f,.72f,.31f,.135f,.14f,-18*s);
                Tuft(Head,Pink,s*.56f,1.44f,.8f,.2f,.073f,.08f,-18*s);
                Tuft(Head,White,s*.225f,1.39f,1.062f,.113f,.151f,.08f);
                Tuft(Head,Ink,s*.216f,1.385f,1.115f,.07f,.106f,.048f);
                Tuft(Head,White,s*.216f-.019f,1.431f,1.156f,.026f,.031f,.019f);
                Tuft(Head,Cream,s*.251f,1.67f,.748f,.239f,.183f,.273f);
            }
            Tuft(Head,White,0,1.719f,.852f,.264f,.207f,.26f);
            var result = new Mesh {
                name = "Sheep", vertices = vertices.ToArray(), uv = uv.ToArray(),
                triangles = triangles.ToArray(), bindposes = bind, boneWeights = weights.ToArray()
            };
            result.RecalculateNormals();
            return result;
        }

        internal void Dispose()
        {
            if (Application.isPlaying) { Object.Destroy(mesh); Object.Destroy(Paint); }
            else { Object.DestroyImmediate(mesh); Object.DestroyImmediate(Paint); }
        }
    }
}
