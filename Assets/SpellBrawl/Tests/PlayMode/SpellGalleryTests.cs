#if UNITY_EDITOR
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace SpellBrawl.PlayTests
{
    public sealed class SpellGalleryTests : SceneInputTest
    {
        SpellGallery gallery;
        MatchState Frame => Read<MatchState>(gallery,"frame");

        SpellDemo Select(int index)
        {
            const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
            int tab = index < Cards.UltimateStart ? 0 : index < Cards.ItemStart ? 1 : 2;
            typeof(SpellGallery).GetField("tab",fields).SetValue(gallery,tab);
            gallery.SendMessage("Select",index);
            // Advance real inputs at 30 Hz without depending on the Editor frame rate.
            typeof(SpellGallery).GetField("paused",fields).SetValue(gallery,true);
            var demo = Read<SpellDemo>(gallery,"demo");
            Assert.AreEqual(index,demo.index);
            return demo;
        }

        IEnumerator Show(SpellDemo demo, int step)
        {
            while (demo.Steps < step) demo.Step();
            yield return null;
            if (!Headless) BatchRepaint(gallery);
            Assert.AreEqual(step,demo.Steps);
            Assert.That(Frame.time,Is.EqualTo(demo.match.time).Within(.006));
        }

        [UnityTest]
        public IEnumerator EveryCardPlaysInSpellsAndRestartsItsDemo()
        {
            yield return Open("Spells");
            gallery = Camera.main.GetComponent<SpellGallery>();
            for (int i=0; i<Cards.All.Length; ++i)
            {
                string id = Cards.All[i].id;
                var demo = Select(i);
                yield return Show(demo,id == "hook" ? 19 : 25);
                var caster = Frame.players[0];
                if (i >= Cards.ItemStart) CollectionAssert.Contains(caster.picks,id);
                else
                {
                    int slot = i == 0 ? 0 : i < Cards.UltimateStart ? 1 : 4;
                    Assert.Greater(caster.cd[slot],0,id);
                    var target = Frame.players[id is "blackhole" or "vortex" ? 2 : 1];
                    Assert.AreEqual(id is "hook" or "rootfield",target.root,id);
                    Assert.AreEqual(id == "shuffle",target.stun,id);
                    Assert.AreEqual(id is "frost" or "blizzard",target.frozen,id);
                    Assert.AreEqual(id == "dart",target.poisoned,id);
                    Assert.AreEqual(id == "mute",target.silence,id);
                    Assert.AreEqual(id is "hook" or "tether" or "vortex" or "blackhole",target.pulled,id);
                    Assert.IsFalse(target.disarmed,id);
                    if (id == "hook") Assert.Greater(target.z,-1.5);
                    if (id == "frost") Assert.AreEqual(.55,target.freeze,.001);
                    if (id == "dart" || id == "blackhole")
                    {
                        yield return Show(demo,145);
                        var victim = Frame.players[1];
                        Assert.AreEqual(id == "dart" ? 96 : 86,victim.hp,id);
                        Assert.IsFalse(victim.poisoned || victim.pulled,id);
                    }
                }
                while (demo.Steps < demo.length*30) demo.Step();
                yield return null;
                var replay = Read<SpellDemo>(gallery,"demo");
                Assert.AreNotSame(demo,replay,id);
                Assert.AreEqual(i,replay.index,id);
            }
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator BlizzardSlowsToAStopAndBlinkLeavesTheFieldBeforeItMelts()
        {
            yield return Open("Spells");
            gallery = Camera.main.GetComponent<SpellGallery>();
            var demo = Select(Cards.IndexOf("blizzard"));
            yield return Show(demo,11);
            Assert.IsFalse(Frame.players[0].frozen);
            var running = Frame.players[1];
            Assert.IsTrue(running.frozen);
            yield return Show(demo,55);
            var slowing = Frame.players[1];
            Assert.That(slowing.freeze,Is.GreaterThan(running.freeze).And.LessThan(1d));
            Assert.That(slowing.vz,Is.GreaterThan(0d).And.LessThan(running.vz));
            yield return Show(demo,85);
            var stopped = Frame.players[1];
            Assert.AreEqual(1,stopped.freeze);
            Assert.AreEqual(0,stopped.vz);
            Assert.IsFalse(demo.match.CanJump(demo.match.players[1]));
            Assert.AreEqual(1,Frame.players[2].freeze);
            yield return Show(demo,100);
            Assert.IsTrue(Frame.players[1].frozen);
            Assert.IsFalse(Frame.players[2].frozen);
            Assert.Greater(Frame.players[2].cd[1],0);
            yield return Show(demo,278);
            Assert.AreEqual(stopped.z,Frame.players[1].z);
            Assert.IsTrue(Frame.players[1].frozen);
            yield return Show(demo,290);
            Assert.IsEmpty(Frame.zones);
            Assert.IsFalse(Frame.players[1].frozen);
            Assert.Less(Frame.players[1].vz,0);
        }
    }
}
#endif
