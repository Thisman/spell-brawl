using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace SpellBrawl.Tests
{
    public sealed class SpellAudioTests
    {
        GameObject camera;
        LocalAudio audio;

        [SetUp]
        public void SetUp()
        {
            camera = new GameObject("Spell sound test");
            camera.AddComponent<AudioSource>();
            camera.AddComponent<AudioSource>();
            audio = new LocalAudio(camera,new GameSettings("spellbrawl.test.spells."));
        }

        [TearDown]
        public void TearDown()
        {
            audio.Dispose();
            Object.DestroyImmediate(camera);
        }

        static void CheckClip(AudioClip clip,string name)
        {
            Assert.IsNotNull(clip,name);
            Assert.AreEqual(name,clip.name);
            Assert.AreEqual(1,clip.channels,name);
            Assert.That(clip.length,Is.InRange(.08f,2f),name);
            var data = new float[clip.samples];
            Assert.IsTrue(clip.GetData(data,0),name);
            float peak = 0;
            foreach (float sample in data) peak = Mathf.Max(peak,Mathf.Abs(sample));
            Assert.That(peak,Is.InRange(.05f,.95f),name);
        }

        [Test]
        public void EveryActiveCardHasItsOwnSoundOrDeliberateSilence()
        {
            var heard = new HashSet<AudioClip>();
            for (int i=0; i<Cards.All.Length; ++i)
            {
                string id = Cards.All[i].id;
                audio.PrepareSpell(id);
                var e = new BattleEvent { owner="me",kind=i==0 ? "shoot" : "cast",spell=id };
                var clip = audio.SpellClip(e,"me");
                if (i>=Cards.ItemStart || id is "ice" or "frost" or "blizzard" or "mute")
                {
                    Assert.IsNull(clip,id);
                    continue;
                }
                CheckClip(clip,id);
                Assert.IsTrue(heard.Add(clip),id);
                Assert.AreSame(clip,audio.SpellClip(e,"opponent"),id);
                e.seen = true;
                Assert.IsNull(audio.SpellClip(e,"me"),id);
            }
            Assert.AreEqual(Cards.ItemStart-4,heard.Count);
        }

        [Test]
        public void DelayedImpactsOnlyPlayOnTheirOwnEvents()
        {
            foreach (var card in Cards.All)
            {
                string id = card.id;
                audio.PrepareSpell(id);
                var e = new BattleEvent { owner="me",kind="burst",spell=id };
                var clip = audio.SpellClip(e,"me");
                if (id is "mine" or "bomb" or "meteor" or "geyser" or "fireball"
                    or "leap" or "blackhole" or "quake" or "mirror" or "ricochet" or "anvil")
                    CheckClip(clip,id+"-impact");
                else Assert.IsNull(clip,id);
                e.kind = "hit";
                Assert.IsNull(audio.SpellClip(e,"me"),id);
            }
        }

        [Test]
        public void AllCombatSoundsFadeFromEachEventPosition()
        {
            audio.PrepareSpell("bolt");
            audio.PrepareSpell("fireball");
            var listener = new Point(-7,3);
            foreach (string owner in new[]{"me","other"})
            foreach (string kind in new[]{"cast","shoot","burst","jump","hit","death"})
            {
                var e = new BattleEvent { owner=owner, kind=kind, target="third",
                    spell=kind=="shoot" ? "bolt" : "fireball" };
                foreach (var (distance,expected) in new[]{ (0d,1f), (4d,1f), (14d,2f/3),
                    (Match.InitialRadius,1f/3), (44d,1f/9) })
                {
                    // Offset both axes. The camera and the shrinking rim are unrelated.
                    e.x = listener.x + distance*.6;
                    e.z = listener.z - distance*.8;
                    var sound = audio.NextCombat(e,"me",listener,distance + (owner=="me" ? 0 : 50));
                    Assert.IsNotNull(sound.clip,kind);
                    Assert.AreEqual(expected,sound.gain,.00001f,kind);
                }
            }
        }

        [Test]
        public void MatchingCastsHaveIndependentCooldowns()
        {
            audio.PrepareSpell("fireball");
            var listener = new Point();
            var cast = new BattleEvent {owner="other",kind="cast",spell="fireball",x=24};
            Assert.AreEqual(1f/3,audio.NextCombat(cast,"me",listener,2).gain,.00001f);
            cast.owner = "me";
            cast.x = 0;
            Assert.AreEqual(1,audio.NextCombat(cast,"me",listener,2).gain);
            Assert.IsNull(audio.NextCombat(cast,"me",listener,2.01).clip);
            cast.kind = "burst";
            cast.z = 24;
            var impact = audio.NextCombat(cast,"me",listener,2.01);
            Assert.AreEqual("fireball-impact",impact.clip.name);
            Assert.AreEqual(1f/3,impact.gain,.00001f);
            cast.seen = true;
            Assert.IsNull(audio.NextCombat(cast,"me",listener,3).clip);
        }

        [Test]
        public void LoadoutsIncludeOtherPlayersAndKeepGalleryIsolated()
        {
            var me = new PlayerState {id="me",picks=new[]{"heal"}};
            var foe = new PlayerState {id="other",picks=new[]{"meteor","ice"}};
            var bot = new PlayerState {id="bot",bot=true,picks=new[]{"hook"}};
            audio.PrepareBattle(new[]{me,foe,bot});
            var cast = new BattleEvent {owner=foe.id,kind="cast",spell="meteor",z=24};
            Assert.IsNull(audio.NextCombat(cast,me.id,me,0,"meteor").clip);
            Assert.IsNull(audio.NextCombat(cast,foe.id,me,0,"heal").clip);
            Assert.AreEqual("meteor",audio.NextCombat(cast,me.id,me,0).clip.name);
            cast.kind = "burst";
            Assert.AreEqual("meteor-impact",audio.NextCombat(cast,me.id,me,1.7).clip.name);
            Assert.AreEqual(1,audio.NextCombat(cast,foe.id,me,3,"meteor").gain);
            cast.kind = "cast";
            cast.spell = "ice";
            Assert.IsNull(audio.NextCombat(cast,me.id,me,4).clip);
            cast.owner = bot.id;
            cast.spell = "hook";
            Assert.AreEqual("hook",audio.NextCombat(cast,me.id,me,5).clip.name);
        }

        [Test]
        public void CombatFeedbackUsesTheVictimsPosition()
        {
            var match = Match.CreateSeeded(new[]{new Player {id="me",picks=new[]{"ray"}},
                new Player {id="other",picks=new[]{"hook"}}},51);
            var me = match.players[0];
            var foe = match.players[1];
            me.x = foe.x = 0;
            me.z = 12;
            foe.z = -12;
            match.Hit(foe,me,"hook",10);
            match.Hit(me,foe,"ray",150);
            var events = match.Snapshot().events;
            var hurt = audio.NextCombat(events[0],me.id,me,1);
            Assert.AreEqual("hurt",hurt.clip.name);
            Assert.AreEqual(1,hurt.gain);
            var hit = audio.NextCombat(events[1],me.id,me,1);
            Assert.AreEqual("hit",hit.clip.name);
            Assert.AreEqual(1f/3,hit.gain,.00001f);
            var death = audio.NextCombat(events[2],me.id,me,1);
            Assert.AreEqual("death",death.clip.name);
            Assert.AreEqual(1f/3,death.gain,.00001f);
            Assert.AreEqual(1,audio.NextCombat(events[2],me.id,foe,2).gain);
            Assert.IsNull(audio.NextCombat(events[1],me.id,me,3,"ray").clip);
        }

        [Test]
        public void GalleryAndBattleUseTheSameCues()
        {
            // Counterattacks and Berserk's automatic bolts should not interrupt
            // the selected preview even if the player already has their clips.
            audio.PrepareSpell("bolt");
            audio.PrepareSpell("fireball");
            for (int i=0; i<Cards.ItemStart; ++i)
            {
                var demo = new SpellDemo(i);
                string id = Cards.All[i].id;
                audio.PrepareSpell(id);
                var heard = new List<string>();
                while (demo.Steps < demo.length*30)
                {
                    demo.Step();
                    foreach (var e in demo.match.Snapshot().events)
                    {
                        var preview = audio.SpellClip(e,"p0",id);
                        if (e.spell!=id || e.owner!="p0") Assert.IsNull(preview,id);
                        else Assert.AreSame(audio.SpellClip(e,"p0"),preview,id);
                        if (preview) heard.Add(preview.name);
                    }
                }
                if (id is "ice" or "frost" or "blizzard" or "mute") Assert.IsEmpty(heard,id);
                else Assert.AreEqual(1,heard.FindAll(name=>name==id).Count,id);
                if (id is "meteor" or "mine" or "bomb" or "leap" or "geyser" or "fireball" or "blackhole" or "anvil")
                    CollectionAssert.AreEqual(new[]{id,id+"-impact"},heard,id);
                if (id=="quake") Assert.AreEqual(3,heard.FindAll(name=>name=="quake-impact").Count);
            }
        }
    }
}
