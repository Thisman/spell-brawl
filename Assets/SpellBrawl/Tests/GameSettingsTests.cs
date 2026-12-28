using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;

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
            foreach (string key in new[]{"masterVolume","uiVolume","battleVolume","mute","sensitivity","scrollSpeed","invertY"})
                PlayerPrefs.DeleteKey(prefix+key);
            for (int i=0;i<6;i++) PlayerPrefs.DeleteKey(prefix+"binding."+i);
            PlayerPrefs.Save();
        }

        [Test]
        public void CombatBindingsSwapPersistAndProtectMovement()
        {
            var keys = settings.Bindings;
            Assert.IsTrue(keys.Assign(1,Key.E));
            Assert.IsTrue(keys.Assign(0,Key.Space));
            Assert.IsTrue(keys.Assign(3,Key.Digit0));
            Assert.IsTrue(keys.Assign(4,CombatBindings.Back));
            keys = new GameSettings(prefix).Bindings;
            Assert.AreEqual(Key.E,keys[1]);
            Assert.AreEqual(Key.Q,keys[2]);
            Assert.AreEqual(Key.Space,keys[0]);
            Assert.AreEqual(CombatBindings.Left,keys[5]);
            Assert.AreEqual("0",keys.Label(3,true));
            Assert.AreEqual("M4",keys.Label(4,false));
            foreach (var key in new[]{Key.W,Key.A,Key.S,Key.D,Key.C,Key.V,Key.M,Key.Escape,Key.UpArrow,Key.None})
                Assert.IsFalse(keys.Assign(0,key));
            Assert.AreEqual(Key.Space,keys[0]);
            PlayerPrefs.SetInt(prefix+"binding.2",(int)Key.E);
            Assert.AreEqual(Key.Q,new GameSettings(prefix).Bindings[1]);
            keys.Reset();
            Assert.AreEqual(CombatBindings.Left,new GameSettings(prefix).Bindings[0]);
        }

        [Test]
        public void CharacterPixelationIsSharedAndOnlyAuthoredInTheInspector()
        {
            Assert.IsNull(typeof(GameSettings).GetProperty("CharacterPixelation"));
            var shared = MageAnimationSettings.Load();
            Assert.IsNotNull(shared);
            Assert.That(shared.CharacterPixelation,Is.InRange(0f,1f));
#if !UNITY_SERVER
            MageAnimationSettings.ApplyPixelation();
            Assert.AreEqual(shared.CharacterPixelation-.5f,Shader.GetGlobalFloat("_SpellBrawlHeroPixelationOffset"));
#endif
            var settings = ScriptableObject.CreateInstance<MageAnimationSettings>();
            try
            {
                Assert.AreEqual(.5f,settings.CharacterPixelation);
                using var inspector = new UnityEditor.SerializedObject(settings);
                var pixelation = inspector.FindProperty("characterPixelation");
                foreach (float input in new[] {-1f, 0f, .375f, .5f, 1f, 2f})
                {
                    pixelation.floatValue = input;
                    inspector.ApplyModifiedPropertiesWithoutUndo();
                    Assert.AreEqual(Mathf.Clamp01(input),settings.CharacterPixelation);
                }
                Assert.AreEqual(3f,settings.DeathDuration);
            }
            finally { Object.DestroyImmediate(settings); }
        }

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
                owner.AddComponent<AudioSource>();
                owner.AddComponent<AudioSource>();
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
            Assert.AreEqual(.25f,LocalUi.SliderValue(0,456,true));
            Assert.AreEqual(2,LocalUi.SliderValue(456,456,true));
            Assert.AreEqual(.75f,LocalUi.SliderValue(150,200,false));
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
        }
    }
}
