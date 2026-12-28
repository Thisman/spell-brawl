using UnityEditor;
using UnityEngine;

namespace SpellBrawl.Editor
{
    [CustomEditor(typeof(MageModel))]
    internal sealed class MageModelEditor : UnityEditor.Editor
    {
        PreviewRenderUtility preview;
        MageModel model;
        int skin, hat, robe, wand;
        float turn = 165, speed;
        bool daylight, playing, rebuild;
        double previous;

        void OnEnable() => previous = EditorApplication.timeSinceStartup;

        void OnDisable()
        {
            preview?.Cleanup();
            preview = null;
        }

        public override bool RequiresConstantRepaint() => playing;

        void Render(MageModel source, Rect rect)
        {
            if (preview == null)
            {
                preview = new PreviewRenderUtility();
                var camera = preview.camera;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = new Color(.09f,.055f,.16f);
                camera.nearClipPlane = .05f;
                camera.farClipPlane = 30;
                camera.fieldOfView = 31;
                float scale = source.Detail ? 1 : .77f;
                camera.transform.position = new Vector3(0,2,-6.8f)*scale;
                camera.transform.LookAt(Vector3.up*1.22f*scale);
            }
            if (!model)
            {
                model = Instantiate(source);
                preview.AddSingleGO(model.gameObject);
                model.transform.position = Vector3.zero;
                model.gameObject.SetActive(true);
                rebuild = true;
            }
            if (rebuild)
            {
                model.Configure(skin,hat | robe<<2 | wand<<4,daylight);
                rebuild = false;
            }
            double now = EditorApplication.timeSinceStartup;
            float dt = Mathf.Clamp((float)(now-previous),0,.1f);
            previous = now;
            model.transform.rotation = Quaternion.Euler(0,turn,0);
            if (playing) model.Tick((float)now,dt,speed);
            preview.BeginPreview(rect,GUIStyle.none);
            preview.Render(true);
            GUI.DrawTexture(rect,preview.EndPreview(),ScaleMode.StretchToFill,false);
        }

        public override void OnInspectorGUI()
        {
            var source = (MageModel)target;
            if (Application.isPlaying || !source.body || source.styles.Length != 4 || !MageParts.Shared)
            {
                DrawDefaultInspector();
                return;
            }
            EditorGUILayout.LabelField("Outfit preview",EditorStyles.boldLabel);
            var rect = GUILayoutUtility.GetRect(120,210,GUILayout.ExpandWidth(true));
            if (Event.current.type == EventType.Repaint) Render(source,rect);
            turn = EditorGUILayout.Slider("Rotation",turn,0,360);
            EditorGUI.BeginChangeCheck();
            skin = EditorGUILayout.IntSlider("Palette",skin,0,5);
            hat = EditorGUILayout.IntSlider("Hat",hat,0,3);
            robe = EditorGUILayout.IntSlider("Robe",robe,0,3);
            wand = EditorGUILayout.IntSlider("Staff",wand,0,3);
            if (!source.Detail) daylight = EditorGUILayout.Toggle("Daylight",daylight);
            if (EditorGUI.EndChangeCheck()) rebuild = true;
            using (new EditorGUILayout.HorizontalScope())
            {
                playing = GUILayout.Toggle(playing,"Animate");
                speed = GUILayout.Toggle(speed > 0,"Run") ? 5 : 0;
                if (GUILayout.Button("Cast") && model) { playing = true; model.Cast(); }
            }
            EditorGUILayout.HelpBox("Preview controls are temporary. Edit the equipment prefabs below to change all outfits.",MessageType.Info);
            if (DrawDefaultInspector() && model) DestroyImmediate(model.gameObject);
        }
    }
}
