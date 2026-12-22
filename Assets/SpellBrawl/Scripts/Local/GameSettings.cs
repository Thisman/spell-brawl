using System;
using UnityEngine;
using static UnityEngine.Mathf;

namespace SpellBrawl
{
    // One instance per scene, shared by its controls, menu and audio sources.
    // Percentages are saved as integers so the sliders reopen on the same step.
    public sealed class GameSettings
    {
        readonly string prefix;
        bool dirty;
        static readonly int[] resolutions = { 0,720,900,1080,1440,2160 };
        int resolutionHeight;
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        int appliedWidth,appliedHeight;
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
            int saved = PlayerPrefs.GetInt(prefix+"resolutionHeight",720);
            resolutionHeight = Array.IndexOf(resolutions,saved)>=0 ? saved : 720;
        }

        public int ResolutionHeight => resolutionHeight;
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        public Vector2Int ResolutionSize => MobileRenderSize(Screen.width,Screen.height,resolutionHeight);
#else
        public Vector2Int ResolutionSize => RenderSize(Screen.width,Screen.height,resolutionHeight);
#endif

        internal static Vector2Int RenderSize(int width,int height,int targetHeight)
        {
            if (targetHeight==0 || height<=0) return new Vector2Int(width,height);
            return new Vector2Int(RoundToInt(width*(float)targetHeight/height),targetHeight);
        }

        // Keep the OS display, safe area and touch coordinates native. Only
        // the 3D world gets a smaller URP render target on handhelds.
        internal static float MobileRenderScale(int width,int height,int targetHeight)
        {
            int shorter=Min(width,height);
            return targetHeight<=0 || shorter<=0 ? 1f : Clamp(targetHeight/(float)shorter,.1f,1f);
        }

        internal static Vector2Int MobileRenderSize(int width,int height,int targetHeight)
        {
            float scale=MobileRenderScale(width,height,targetHeight);
            return new Vector2Int(RoundToInt(width*scale),RoundToInt(height*scale));
        }

        internal static int NextResolution(int current,int direction,int nativeLimit=int.MaxValue)
        {
            if (direction==0) return current;
            int index=Array.IndexOf(resolutions,current);
            do index=(index+resolutions.Length+Math.Sign(direction))%resolutions.Length;
            while (resolutions[index]!=0 && resolutions[index]>=nativeLimit);
            return resolutions[index];
        }

        public void StepResolution(int direction)
        {
            int limit=int.MaxValue;
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            limit=Min(Screen.width,Screen.height);
#endif
            Set(ref resolutionHeight,"resolutionHeight",NextResolution(resolutionHeight,direction,limit));
            ApplyResolution();
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")]
        static extern void SpellBrawl_SetResolution(int height);
#endif

        internal void ApplyResolution()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            SpellBrawl_SetResolution(resolutionHeight);
#elif (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline is
                UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset pipeline)
            {
                appliedWidth=Screen.width;
                appliedHeight=Screen.height;
                pipeline.renderScale=MobileRenderScale(appliedWidth,appliedHeight,resolutionHeight);
            }
#elif UNITY_STANDALONE && !UNITY_EDITOR && !UNITY_SERVER
            var size = resolutionHeight==0
                ? new Vector2Int(Display.main.systemWidth,Display.main.systemHeight)
                : ResolutionSize;
            Screen.SetResolution(size.x,size.y,Screen.fullScreenMode);
#endif
        }

        internal void UpdateDisplaySize()
        {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            if (appliedWidth!=Screen.width || appliedHeight!=Screen.height) ApplyResolution();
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
