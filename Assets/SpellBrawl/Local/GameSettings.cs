using System;
using UnityEngine;
using static UnityEngine.Mathf;

namespace SpellBrawl
{
    // One instance per scene, shared by its controls, menu and audio sources.
    // Percentages are saved as integers so the sliders reopen on the same step.
    public sealed class GameSettings
    {
        public const int DefaultDeathDuration = 3;
        internal const int MaxDeathDuration = 6;
        readonly string prefix;
        bool dirty;
        int master, menu, battle, sensitivity, scroll, mute, invert, deathDuration;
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
            deathDuration = Clamp(PlayerPrefs.GetInt(prefix+"deathDuration",DefaultDeathDuration),0,MaxDeathDuration);
            mute = PlayerPrefs.GetInt(prefix+"mute")==1 ? 1 : 0;
            invert = PlayerPrefs.GetInt(prefix+"invertY")==1 ? 1 : 0;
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

        public int DeathDuration
        {
            get => deathDuration;
            set => Set(ref deathDuration,"deathDuration",Clamp(value,0,MaxDeathDuration));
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
