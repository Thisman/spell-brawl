using System.Linq;
using UnityEditor;
using UnityEngine;

namespace SpellBrawl.Editor
{
    [CustomEditor(typeof(MageModel))]
    internal sealed class MageModelEditor : UnityEditor.Editor
    {
        PreviewRenderUtility preview;
        SerializedObject sharedSettings;
        MageModel model;
        static readonly string[] Names = Enumerable.Range(1,OutfitCode.Count)
            .Select(id => OutfitEditor.CharacterName(true,id)).ToArray();
        float turn = 165, speed;
        bool playing;
        double previous;

        void OnEnable()
        {
            previous = EditorApplication.timeSinceStartup;
            var asset = MageAnimationSettings.Load();
            if (asset) sharedSettings = new SerializedObject(asset);
        }

        void OnDisable()
        {
            preview?.Cleanup();
            preview = null;
            sharedSettings?.Dispose();
            sharedSettings = null;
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
            }
            int outfit = OutfitCode.ForCharacter(source.previewCharacter);
            if (model.Outfit != outfit || model.previewDaylight != source.previewDaylight)
            {
                model.previewDaylight = source.previewDaylight;
                model.Configure(OutfitCode.Palette(outfit),outfit,!source.Detail && source.previewDaylight);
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
            if (sharedSettings?.targetObject)
            {
                sharedSettings.Update();
                EditorGUILayout.PropertyField(sharedSettings.FindProperty("characterPixelation"),
                    new GUIContent("Pixelation (all heroes)", "Saved in MageAnimationSettings. 0 = off, 1 = maximum."));
                if (sharedSettings.ApplyModifiedProperties()) Repaint();
            }
            if (Application.isPlaying || !source.body || !MageParts.Shared ||
                source.characters == null || source.characters.Length != Names.Length ||
                source.characters.Any(hero => !hero || !hero.surface || !hero.motion))
            {
                DrawDefaultInspector();
                return;
            }
            EditorGUILayout.LabelField("Character preview",EditorStyles.boldLabel);
            var rect = GUILayoutUtility.GetRect(120,210,GUILayout.ExpandWidth(true));
            if (Event.current.type == EventType.Repaint) Render(source,rect);
            turn = EditorGUILayout.Slider("Rotation",turn,0,360);
            serializedObject.Update();
            var character = serializedObject.FindProperty(nameof(MageModel.previewCharacter));
            var daylight = serializedObject.FindProperty(nameof(MageModel.previewDaylight));
            EditorGUI.BeginChangeCheck();
            int selected = EditorGUILayout.Popup("Character",Mathf.Clamp(character.intValue,1,Names.Length)-1,Names);
            if (EditorGUI.EndChangeCheck()) character.intValue = selected+1;
            if (!source.Detail) EditorGUILayout.PropertyField(daylight,new GUIContent("Daylight"));
            using (new EditorGUILayout.HorizontalScope())
            {
                playing = GUILayout.Toggle(playing,"Animate");
                speed = GUILayout.Toggle(speed > 0,"Run") ? 5 : 0;
                if (GUILayout.Button("Cast") && model) { playing = true; model.Cast(); }
            }
            EditorGUILayout.HelpBox("Preview only. The player's character is unchanged.",MessageType.Info);
            DrawPropertiesExcluding(serializedObject,"m_Script",character.name,daylight.name);
            if (serializedObject.ApplyModifiedProperties() && model) DestroyImmediate(model.gameObject);
        }
    }
}
