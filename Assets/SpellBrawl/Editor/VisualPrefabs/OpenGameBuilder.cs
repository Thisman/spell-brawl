using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;
using static SpellBrawl.Editor.VisualPrefabBuilder;

namespace SpellBrawl.Editor
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class OpenGameBuilder
    {
        internal const string Folder = Root+"Art/OpenGame/";
        const string Input = "Logs/OpenGame/";
        static readonly string[] Names = Enumerable.Range(1,OutfitCode.Count)
            .Select(i => OutfitCode.Hero(i).key).ToArray();

        [MenuItem("Spell Brawl/Art/Import OpenGame heroes")]
        public static void Import()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before importing art.");
            foreach (string name in Names)
                if (!File.Exists(Input+name+".mesh") || !File.Exists(Input+name+".poses.json"))
                    throw new FileNotFoundException("Prepare "+name+" with Tools/Art/opengame_poses.py and opengame_mesh.py first.");
            if (!AssetDatabase.IsValidFolder(Folder.TrimEnd('/')))
                AssetDatabase.CreateFolder(Root+"Art","OpenGame");
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                foreach (string name in Names) ImportHero(name,scene);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }

            if (!File.Exists(Prefabs+"Models/Mage.prefab") || !File.Exists(Prefabs+"Models/Mage Preview.prefab"))
                Build();
            foreach (string name in new[] {"Mage","Mage Preview"})
            {
                string path = Prefabs+"Models/"+name+".prefab";
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    Populate(root.GetComponent<MageModel>());
                    if (!PrefabUtility.SaveAsPrefabAsset(root,path)) throw new IOException(path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            ResizeDressingRoom();
        }

        static void ResizeDressingRoom()
        {
            const string path = Prefabs+"Environment/Dressing Room.prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var room = root.GetComponent<DressingRoom>();
                using var data = new SerializedObject(room);
                var previews = data.FindProperty("previews");
                var reference = (MageModel)previews.GetArrayElementAtIndex(0).objectReferenceValue;
                var source = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs+"Models/Mage Preview.prefab");
                int existing = previews.arraySize;
                // Shrinking a serialized array alone leaves the nested preview objects in the scene.
                for (int i=existing-1; i>=Names.Length; --i)
                {
                    if (previews.GetArrayElementAtIndex(i).objectReferenceValue is MageModel unused)
                        Object.DestroyImmediate(unused.gameObject);
                }
                previews.arraySize = Names.Length;
                for (int i=0; i<Names.Length; ++i)
                {
                    var field = previews.GetArrayElementAtIndex(i);
                    var slot = i < existing ? (MageModel)field.objectReferenceValue : null;
                    if (!slot)
                    {
                        var instance = (GameObject)PrefabUtility.InstantiatePrefab(source,reference.transform.parent);
                        instance.name = "Mage Preview "+(i+1);
                        instance.SetActive(false);
                        instance.transform.SetLocalPositionAndRotation(reference.transform.localPosition,
                            reference.transform.localRotation);
                        instance.transform.localScale = reference.transform.localScale;
                        PrefabUtility.RecordPrefabInstancePropertyModifications(instance);
                        PrefabUtility.RecordPrefabInstancePropertyModifications(instance.transform);
                        slot = instance.GetComponent<MageModel>();
                        field.objectReferenceValue = slot;
                    }
                    slot.previewCharacter = i+1;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(slot);
                }
                data.ApplyModifiedPropertiesWithoutUndo();
                if (!PrefabUtility.SaveAsPrefabAsset(root,path)) throw new IOException(path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        internal static void Populate(MageModel model)
        {
            var actors = Array.ConvertAll(Names, name => AssetDatabase.LoadAssetAtPath<GameObject>(Folder+name+".prefab"));
            if (Array.Exists(actors,go => !go))
                throw new FileNotFoundException("Run Spell Brawl/Art/Import OpenGame heroes first.");

            var parent = model.body;
            parent.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
            parent.localScale = Vector3.one;
            parent.gameObject.SetActive(true);
            model.previewCharacter = 1;
            model.characters = Array.ConvertAll(actors, actor => actor.GetComponent<MageCharacter>());
            // Migrate old nested models once. Each slot now creates only the
            // selected rig and keeps it for subsequent visits.
            for (int i=parent.childCount-1; i>=0; --i)
            {
                var child = parent.GetChild(i).gameObject;
                if (child.TryGetComponent<MageCharacter>(out _) ||
                    PrefabUtility.GetPrefabInstanceStatus(child)==PrefabInstanceStatus.MissingAsset)
                    Object.DestroyImmediate(child);
            }
            EditorUtility.SetDirty(model);
        }

        static T Store<T>(string path, T value) where T : Object
        {
            var saved = AssetDatabase.LoadAssetAtPath<T>(path);
            value.name = Path.GetFileNameWithoutExtension(path);
            if (!saved)
            {
                AssetDatabase.CreateAsset(value,path);
                return value;
            }
            // CopySerialized leaves a live skinned mesh's GPU buffers at their
            // previous stride and size. Rebuild through Mesh to notify renderers.
            if (saved is Mesh dst && value is Mesh src)
            {
                dst.Clear(false);
                dst.vertices = src.vertices;
                dst.uv = src.uv;
                dst.normals = src.normals;
                dst.triangles = src.triangles;
                dst.bindposes = src.bindposes;
                dst.boneWeights = src.boneWeights;
                dst.UploadMeshData(false);
            }
            else EditorUtility.CopySerialized(value,saved);
            Object.DestroyImmediate(value);
            EditorUtility.SetDirty(saved);
            AssetDatabase.SaveAssetIfDirty(saved);
            return saved;
        }

        static void ImportHero(string name, Scene scene)
        {
            string path = Folder+name;
            var motion = ScriptableObject.CreateInstance<HeroMotion>();
            JsonUtility.FromJsonOverwrite(File.ReadAllText(Input+name+".poses.json"),motion);
            var expected = new[] {"Idle","Run","Jump","Attack","Death","Dance"};
            if (motion.bones.Length is not (22 or 52) || motion.bones[0].name != "Hips" || motion.clips.Length != expected.Length)
                throw new InvalidDataException("Invalid skeleton for "+name);
            for (int i=0; i<expected.Length; ++i)
            {
                var clip = motion.clips[i];
                if (clip.name != expected[i] || clip.fps != MageModel.PoseRate || clip.frames.Length < (i==3 ? 23 : 2)
                    || Array.Exists(clip.frames, f=> f.rotations.Length != motion.bones.Length))
                    throw new InvalidDataException(name+" invalid clip "+expected[i]);
            }
            motion.spine = Array.FindIndex(motion.bones,b=> b.name=="Spine");
            if (motion.spine != 9) throw new InvalidDataException(name+" unexpected upper body order.");
            var root = new GameObject(name);
            SceneManager.MoveGameObjectToScene(root,scene);
            var hero = root.AddComponent<MageCharacter>();
            var bones = hero.bones = new Transform[motion.bones.Length];
            var bind = new Matrix4x4[bones.Length];
            for (int i=0; i<bones.Length; ++i)
            {
                var source = motion.bones[i];
                var node = bones[i] = new GameObject(source.name).transform;
                node.SetParent(source.parent < 0 ? root.transform : bones[source.parent],false);
                node.localPosition = source.position;
                bind[i] = node.worldToLocalMatrix * root.transform.localToWorldMatrix;
            }

            using var reader = new BinaryReader(File.OpenRead(Input+name+".mesh"));
            var mesh = ReadMesh(reader,motion.bones,bind);
            var map = new Texture2D(256,256,TextureFormat.RGB24,false);
            map.LoadRawTextureData(reader.ReadBytes(256*256*3));
            map.Apply();
            if (reader.BaseStream.Position != reader.BaseStream.Length) throw new InvalidDataException(name);
            var png = path+".png";
            File.WriteAllBytes(png,map.EncodeToPNG());
            Object.DestroyImmediate(map);
            AssetDatabase.ImportAsset(png,ImportAssetOptions.ForceSynchronousImport);
            var material = new Material(Resources.Load<Shader>("PixelHero"));
            material.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(png);
            material.SetFloat("_Height",mesh.bounds.size.y);
            hero.motion = Store(path+".poses.asset",motion);
            var surface = hero.surface = root.AddComponent<SkinnedMeshRenderer>();
            surface.sharedMesh = Store(path+".asset",mesh);
            surface.sharedMaterial = Store(path+".mat",material);
            surface.bones = bones;
            surface.rootBone = bones[0];
            surface.localBounds = new Bounds(Vector3.zero,Vector3.one*4.8f);
            surface.shadowCastingMode = ShadowCastingMode.Off;
            surface.receiveShadows = false;
            surface.lightProbeUsage = LightProbeUsage.Off;
            surface.reflectionProbeUsage = ReflectionProbeUsage.Off;
            hero.Pose(hero.motion.clips[0].frames[0]);
            if (!PrefabUtility.SaveAsPrefabAsset(root,path+".prefab")) throw new IOException(path);
            Object.DestroyImmediate(root);
        }

        static Mesh ReadMesh(BinaryReader reader, HeroMotion.Bone[] bones, Matrix4x4[] bind)
        {
            if (new string(reader.ReadChars(4)) != "SBG1") throw new InvalidDataException("Unknown rig format");
            int count = reader.ReadInt32(), corners = reader.ReadInt32()*3, groups = reader.ReadInt32();
            if (count < 3 || count > 65535 || corners < 3 || corners > 65535 || groups != bones.Length)
                throw new InvalidDataException("Invalid character size");
            var map = new int[groups];
            for (int i=0; i<groups; ++i)
            {
                string name = Encoding.ASCII.GetString(reader.ReadBytes(reader.ReadByte()));
                map[i] = Array.FindIndex(bones,b => b.name == name);
                if (map[i]<0) throw new InvalidDataException("Unknown joint "+name);
            }
            var vertices = new Vector3[count];
            var weights = new BoneWeight[count];
            for (int i=0; i<count; ++i)
            {
                vertices[i] = new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
                weights[i] = new BoneWeight {
                    boneIndex0=map[reader.ReadByte()], boneIndex1=map[reader.ReadByte()],
                    boneIndex2=map[reader.ReadByte()], boneIndex3=map[reader.ReadByte()],
                    weight0=reader.ReadSingle(), weight1=reader.ReadSingle(),
                    weight2=reader.ReadSingle(), weight3=reader.ReadSingle()
                };
            }
            // Preserve a common normal across UV cuts. Part of the face normal
            // remains for large facets, without amplifying noise in the scan.
            var sourceIds = new int[corners];
            var smooth = new Vector3[count];
            var positions = new Vector3[corners];
            var skin = new BoneWeight[corners];
            var uv = new Vector2[corners];
            var triangles = new int[corners];
            for (int i=0; i<corners; ++i)
            {
                int index = reader.ReadInt32();
                sourceIds[i] = index;
                positions[i] = vertices[index];
                skin[i] = weights[index];
                uv[i] = new Vector2(reader.ReadSingle(),reader.ReadSingle());
                triangles[i] = i;
            }
            var mesh = new Mesh { vertices=positions, uv=uv, triangles=triangles, bindposes=bind, boneWeights=skin };
            mesh.RecalculateNormals();
            var normals = mesh.normals;
            for (int i=0; i<corners; ++i) smooth[sourceIds[i]] += normals[i];
            for (int i=0; i<corners; ++i)
                normals[i] = Vector3.Lerp(normals[i],smooth[sourceIds[i]].normalized,.78f).normalized;
            mesh.normals = normals;
            return mesh;
        }
    }
}
