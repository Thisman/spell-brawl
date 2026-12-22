using NUnit.Framework;
using UnityEngine;

namespace SpellBrawl.Tests
{
    public sealed class GameSettingsTests
    {
        string prefix;
        GameSettings settings;

        [SetUp]
        public void SetUp()
        {
            prefix = "spellbrawl.test."+System.Guid.NewGuid().ToString("N")+".";
            settings = new GameSettings(prefix);
        }

        [TearDown]
        public void Clean()
        {
            foreach (string key in new[]{"masterVolume","uiVolume","battleVolume","mute","sensitivity","scrollSpeed","invertY","resolutionHeight"})
                PlayerPrefs.DeleteKey(prefix+key);
            PlayerPrefs.Save();
        }

        [Test]
        public void ResolutionWrapsThroughNativeAndRestoresWithoutChangingOtherSettings()
        {
            Assert.AreEqual(720,settings.ResolutionHeight);
            foreach (int height in new[]{900,1080,1440,2160,0,720})
            {
                settings.StepResolution(1);
                settings.Save();
                Assert.AreEqual(height,new GameSettings(prefix).ResolutionHeight);
            }
            settings.StepResolution(-1);
            Assert.AreEqual(0,settings.ResolutionHeight);
            Assert.AreEqual(1,settings.MasterVolume);
            PlayerPrefs.SetInt(prefix+"resolutionHeight",-300);
            Assert.AreEqual(720,new GameSettings(prefix).ResolutionHeight);
        }

        [TestCase(2560,1440,720,1280,720)]
        [TestCase(1600,1000,900,1440,900)]
        [TestCase(2560,1080,1080,2560,1080)]
        [TestCase(1366,768,0,1366,768)]
        public void ResolutionPreservesTheWindowAspect(int w,int h,int target,int x,int y) =>
            Assert.AreEqual(new Vector2Int(x,y),GameSettings.RenderSize(w,h,target));

        [TestCase(2400,1080,720,1600,720)]
        [TestCase(1080,2400,720,720,1600)]
        [TestCase(2048,1536,900,1200,900)]
        [TestCase(1280,720,2160,1280,720)]
        [TestCase(2732,2048,0,2732,2048)]
        [TestCase(0,0,720,0,0)]
        public void MobileRenderingFitsTheShortEdgeAndNeverUpscales(int w,int h,int target,int x,int y) =>
            Assert.AreEqual(new Vector2Int(x,y),GameSettings.MobileRenderSize(w,h,target));

        [TestCase(900,1,1080,0)]
        [TestCase(0,-1,1080,900)]
        [TestCase(0,-1,720,0)]
        [TestCase(0,1,720,0)]
        [TestCase(2160,-1,1536,1440)]
        public void HandheldSelectorSkipsDuplicateNativeSizes(int current,int direction,int edge,int expected) =>
            Assert.AreEqual(expected,GameSettings.NextResolution(current,direction,edge));

        [Test]
        public void DeathDurationIsAnInspectorValueWithNoPlayerSetting()
        {
            Assert.IsNull(typeof(GameSettings).GetProperty("DeathDuration"));
            Assert.IsNotNull(MageAnimationSettings.Load());
            var animation = ScriptableObject.CreateInstance<MageAnimationSettings>();
            try
            {
                Assert.AreEqual(3,animation.DeathDuration);
                using var inspector = new UnityEditor.SerializedObject(animation);
                var duration = inspector.FindProperty("deathDuration");
                duration.floatValue = -1;
                inspector.ApplyModifiedPropertiesWithoutUndo();
                Assert.AreEqual(0,animation.DeathDuration);
                duration.floatValue = 1.25f;
                inspector.ApplyModifiedPropertiesWithoutUndo();
                Assert.AreEqual(1.25f,animation.DeathDuration);
            }
            finally { Object.DestroyImmediate(animation); }
        }

        [Test]
        public void SettingsPersistAcrossSceneInstancesAndRespectTheOriginalMuteKey()
        {
            Assert.AreEqual(Vector2.one,settings.LookDelta(Vector2.one));
            Assert.AreEqual(1,settings.ScrollSpeed);
            Assert.AreEqual(1,settings.MasterVolume);
            Assert.IsFalse(settings.Muted);
            PlayerPrefs.SetInt(prefix+"mute",1);
            settings = new GameSettings(prefix);
            Assert.IsTrue(settings.Muted);
            settings.Muted = false;
            settings.MasterVolume = .43f;
            settings.UiVolume = .82f;
            settings.BattleVolume = .27f;
            settings.Sensitivity = 1.65f;
            settings.ScrollSpeed = .45f;
            settings.InvertY = true;
            settings.Save();
            var restored = new GameSettings(prefix);
            Assert.IsFalse(restored.Muted);
            Assert.AreEqual(.43f,restored.MasterVolume);
            Assert.AreEqual(.82f,restored.UiVolume);
            Assert.AreEqual(.27f,restored.BattleVolume);
            Assert.AreEqual(.45f,restored.ScrollSpeed);
            Assert.AreEqual(new Vector2(3.3f,-1.65f),restored.LookDelta(new Vector2(2,1)));
        }

        [Test]
        public void VolumeChangesApplyToBothExistingAudioSourcesIndependently()
        {
            var owner = new GameObject("Settings test");
            try
            {
                using var sound = new LocalAudio(owner,settings);
                var sources = owner.GetComponents<AudioSource>();
                Assert.AreEqual(2,sources.Length);
                Assert.AreEqual(.6f,sources[0].volume,.0001f);
                Assert.AreEqual(.6f,sources[1].volume,.0001f);
                settings.MasterVolume = .5f;
                settings.UiVolume = .25f;
                settings.BattleVolume = .9f;
                Assert.AreEqual(.075f,sources[0].volume,.0001f);
                Assert.AreEqual(.27f,sources[1].volume,.0001f);
                sound.Toggle();
                Assert.IsTrue(sources[0].mute && sources[1].mute);
                Assert.IsTrue(new GameSettings(prefix).Muted);
                settings.Muted = false;
                Assert.IsFalse(sources[0].mute || sources[1].mute);
                settings.MasterVolume = 0;
                Assert.AreEqual(0,sources[0].volume);
                Assert.AreEqual(0,sources[1].volume);
            }
            finally { Object.DestroyImmediate(owner); }
        }

        [TestCase("click",true)]
        [TestCase("pick",true)]
        [TestCase("join",true)]
        [TestCase("cast",false)]
        [TestCase("hit",false)]
        [TestCase("ult",false)]
        public void AudioRoutingFollowsCue(string name,bool ui) =>
            Assert.AreEqual(ui,LocalAudio.IsMenuCue(name));

        [Test]
        public void ASliderDragCanReachBothEndsAndStopsThere()
        {
            Assert.AreEqual(0,LocalUi.SliderValue(-20,480,false));
            Assert.AreEqual(.5f,LocalUi.SliderValue(240,480,false));
            Assert.AreEqual(1,LocalUi.SliderValue(502,480,false));
            Assert.AreEqual(.25f,LocalUi.SliderValue(12,480,true));
            Assert.AreEqual(2,LocalUi.SliderValue(468,480,true));
            settings.Sensitivity = 0;
            settings.ScrollSpeed = 1.12f;
            settings.BattleVolume = 2;
            settings.UiVolume = -1;
            Assert.AreEqual(.25f,settings.Sensitivity);
            Assert.AreEqual(1.1f,settings.ScrollSpeed);
            Assert.AreEqual(1,settings.BattleVolume);
            Assert.AreEqual(0,settings.UiVolume);
        }

        [Test]
        public void ScrollStepsEaseTowardTheirTargetAndDraggingTracksTheFinger()
        {
            var motion = new ScrollMotion();
            float y = motion.Step(0,100,-65,0,false,1f/60);
            Assert.That(y,Is.GreaterThan(0).And.LessThan(65));
            for (int i=0;i<60;i++) y = motion.Step(y,100,0,0,false,1f/60);
            Assert.AreEqual(65,y);
            Assert.AreEqual(82,motion.Step(y,100,0,17,true,1f/60));
            Assert.AreEqual(100,motion.Step(82,100,0,99,true,1f/60));
            Assert.AreEqual(0,motion.Step(100,100,0,-200,true,1f/60));
            Assert.AreEqual(0,motion.Step(0,100,0,0,false,1f/60));
            var compact = LocalUi.SettingsPanelRect(980,540);
            var desktop = LocalUi.SettingsPanelRect(1280,720);
            Assert.Less(compact.height,desktop.height);
            Assert.AreEqual(new Vector2(640,360),desktop.center);
        }
    }
}
