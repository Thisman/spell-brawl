using UnityEditor;
using UnityEngine;

namespace SpellBrawl.Editor
{
    // The preview owns a private instance of the same renderer prefab as the scene.
    [CustomEditor(typeof(ProjectileView))]
    internal sealed class ProjectileViewEditor : UnityEditor.Editor
    {
        PreviewRenderUtility preview;
        SpellView effects;
        MeshRenderer[] renderers;
        readonly ShotState sample = new ShotState { id=1, y=1.04 };
        float clock;
        double previous;
        bool playing = true;

        void OnEnable() => previous = EditorApplication.timeSinceStartup;

        void OnDisable()
        {
            preview?.Cleanup();
            preview = null;
        }

        public override bool RequiresConstantRepaint() => playing;

        bool Prepare()
        {
            if (effects) return true;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(VisualPrefabBuilder.SpellPrefabPath);
            if (!prefab) return false;
            var style = (ProjectileView)target;
            var key = style.kind switch { "boulder" => "rock", "rocket" => "recoil", _ => style.kind };
            // Sample the real launch data. Only the fallback shapes have
            // no associated card in the live spell catalogue.
            int index = System.Array.FindIndex(Cards.All, card => card.id == key);
            sample.color = "#a3faff";
            sample.r = .5;
            sample.vx = 20;
            if (index >= 0)
            {
                var demo = new SpellDemo(index);
                while (demo.Steps < 30 && demo.match.shots.Count == 0) demo.Step();
                if (demo.match.shots.Count > 0)
                {
                    var launched = demo.match.shots[0];
                    sample.color = launched.color;
                    sample.r = launched.r;
                    sample.vx = launched.speed;
                    sample.y = launched.y;
                }
            }
            preview = new PreviewRenderUtility();
            var camera = preview.camera;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.09f,.055f,.16f);
            camera.orthographic = true;
            camera.orthographicSize = Mathf.Max(1.7f, (float)sample.r*1.9f);
            camera.transform.position = new Vector3(-.25f,3.8f,-7f);
            camera.transform.LookAt(new Vector3(-.25f,.91f,0));
            camera.nearClipPlane = .05f;
            camera.farClipPlane = 25;
            effects = Instantiate(prefab).GetComponent<SpellView>();
            preview.AddSingleGO(effects.gameObject);
            effects.Bind(camera);
            renderers = null;
            return true;
        }

        void Advance()
        {
            double now = EditorApplication.timeSinceStartup;
            if (playing) clock += Mathf.Min(.1f,(float)(now-previous));
            previous = now;
            effects.PreviewShot((ProjectileView)target,sample,clock);
        }

        public override void OnInspectorGUI()
        {
            var style = (ProjectileView)target;
            EditorGUILayout.LabelField("Flight preview", style.kind, EditorStyles.boldLabel);
            var rect = GUILayoutUtility.GetRect(120,180,GUILayout.ExpandWidth(true));
            if (Event.current.type == EventType.Repaint && Prepare())
            {
                Advance();
                preview.BeginPreview(rect,GUIStyle.none);
                preview.Render(true);
                GUI.DrawTexture(rect,preview.EndPreview(),ScaleMode.StretchToFill,false);
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(playing ? "Pause" : "Play",GUILayout.Width(65))) playing = !playing;
                EditorGUI.BeginChangeCheck();
                float time = GUILayout.HorizontalSlider(clock % 2,0,2);
                if (EditorGUI.EndChangeCheck()) { playing = false; clock = time; }
            }
            EditorGUILayout.HelpBox("Visuals only. The simulation owns motion, collision radius, damage and impact.",MessageType.Info);
            serializedObject.Update();
            if (style.shape == ProjectileView.Shape.Hook)
                DrawPropertiesExcluding(serializedObject,"m_Script","trailLength","trailSteps","sparks","glowSize","glowIntensity");
            else if (style.shape is ProjectileView.Shape.Boulder or ProjectileView.Shape.Fireball)
                DrawPropertiesExcluding(serializedObject,"m_Script","trailLength","trailSteps","sparks");
            else DrawPropertiesExcluding(serializedObject,"m_Script");
            if (serializedObject.ApplyModifiedProperties()) SceneView.RepaintAll();
        }

        void OnSceneGUI()
        {
            if (Event.current.type != EventType.Repaint || !Prepare()) return;
            Advance();
            if (renderers == null || renderers.Length != effects.transform.childCount)
                renderers = effects.GetComponentsInChildren<MeshRenderer>();
            var model = ((ProjectileView)target).transform.localToWorldMatrix;
            foreach (var renderer in renderers)
                if (renderer.enabled && renderer.sharedMaterial.SetPass(0))
                    Graphics.DrawMeshNow(renderer.GetComponent<MeshFilter>().sharedMesh,model);
        }
    }
}
