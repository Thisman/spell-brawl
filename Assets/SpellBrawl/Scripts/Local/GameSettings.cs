using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static UnityEngine.Mathf;

namespace SpellBrawl
{
    // One instance per scene, shared by its controls, menu and audio sources.
    // Percentages are saved as integers so the sliders reopen on the same step.
    public sealed class GameSettings
    {
        readonly string prefix;
        bool dirty;
        static readonly int[] scales = { 50, 60, 70, 80, 90, 100 };
        static readonly int[] samples = { 1, 2, 4 };
        int scale, msaa;
        internal int RenderPercent => scale;
        internal int Samples => msaa;
        internal CombatBindings Bindings { get; }
#if UNITY_EDITOR
        RenderPipelineAsset original;
        UniversalRenderPipelineAsset preview;
#endif
        int master, menu, battle, sensitivity, scroll, mute, invert;
        internal event Action AudioChanged;

        public GameSettings() : this("spellbrawl.") { }

        internal GameSettings(string prefix)
        {
            this.prefix = prefix;
            int Volume(string key) => Clamp(PlayerPrefs.GetInt(prefix+key,100),0,100);
            int Speed(string key) => Clamp(PlayerPrefs.GetInt(prefix+key,100),25,200);
            master = Volume("masterVolume");
            menu = Volume("uiVolume");
            battle = Volume("battleVolume");
            sensitivity = Speed("sensitivity");
            scroll = Speed("scrollSpeed");
            mute = PlayerPrefs.GetInt(prefix+"mute")==1 ? 1 : 0;
            invert = PlayerPrefs.GetInt(prefix+"invertY")==1 ? 1 : 0;
            // The old fixed height changed the window itself. Start at native size.
            int ReadChoice(string key,int[] choices)
            {
                int value = PlayerPrefs.GetInt(prefix+key);
                return Array.IndexOf(choices,value)>=0 ? value : choices[^1];
            }
            scale = ReadChoice("renderPercent",scales);
            msaa = ReadChoice("msaa",samples);
            Bindings = new CombatBindings(prefix);
        }

        internal Vector2Int RenderSize(int width,int height) =>
            new Vector2Int(width*scale/100,height*scale/100);

        static int Step(int[] values,int current,int direction) =>
            values[(Array.IndexOf(values,current)+values.Length+Math.Sign(direction))%values.Length];

        internal void StepScale(int direction) => SetGraphics(Step(scales,scale,direction),msaa);
        internal void StepSamples(int direction) => SetGraphics(scale,Step(samples,msaa,direction));
        internal void ResetGraphics() => SetGraphics(scales[^1],samples[^1]);

        void SetGraphics(int percent,int count)
        {
            Set(ref scale,"renderPercent",percent);
            Set(ref msaa,"msaa",count);
            ApplyGraphics();
            Save();
        }

        internal void ApplyGraphics()
        {
            if (!Application.isPlaying || GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset pipeline)
                return;
#if UNITY_EDITOR
            // Never write a player's preferences into the project's shared URP asset.
            if (!preview)
            {
                if (pipeline.renderScale==scale/100f && pipeline.msaaSampleCount==msaa) return;
                original = QualitySettings.renderPipeline;
                preview = UnityEngine.Object.Instantiate(pipeline);
                QualitySettings.renderPipeline = preview;
            }
            pipeline = preview;
#endif
            pipeline.renderScale = scale/100f;
            pipeline.msaaSampleCount = msaa;
        }

        internal void ReleaseGraphics()
        {
#if UNITY_EDITOR
            if (!preview) return;
            if (QualitySettings.renderPipeline==preview) QualitySettings.renderPipeline = original;
            UnityEngine.Object.Destroy(preview);
#endif
        }

        public float MasterVolume
        {
            get => master/100f;
            set => Set(ref master,"masterVolume",VolumeStep(value),true);
        }

        public float UiVolume
        {
            get => menu/100f;
            set => Set(ref menu,"uiVolume",VolumeStep(value),true);
        }

        public float BattleVolume
        {
            get => battle/100f;
            set => Set(ref battle,"battleVolume",VolumeStep(value),true);
        }

        public float Sensitivity
        {
            get => sensitivity/100f;
            set => Set(ref sensitivity,"sensitivity",SpeedStep(value));
        }

        public float ScrollSpeed
        {
            get => scroll/100f;
            set => Set(ref scroll,"scrollSpeed",SpeedStep(value));
        }

        public bool Muted
        {
            get => mute==1;
            set => Set(ref mute,"mute",value ? 1 : 0,true);
        }

        public bool InvertY
        {
            get => invert==1;
            set => Set(ref invert,"invertY",value ? 1 : 0);
        }

        internal Vector2 LookDelta(Vector2 movement)
        {
            if (InvertY) movement.y = -movement.y;
            return movement*Sensitivity;
        }

        static int VolumeStep(float value) => RoundToInt(Clamp01(value)*100);
        static int SpeedStep(float value) => 5*RoundToInt(Clamp(value,.25f,2)*20);

        void Set(ref int field,string key,int value,bool audio=false)
        {
            if (field==value) return;
            field = value;
            PlayerPrefs.SetInt(prefix+key,value);
            dirty = true;
            if (audio) AudioChanged?.Invoke();
        }

        // Commit on release and on dismissal, avoiding disk writes during a drag.
        public void Save()
        {
            if (!dirty) return;
            PlayerPrefs.Save();
            dirty = false;
        }
    }
}
