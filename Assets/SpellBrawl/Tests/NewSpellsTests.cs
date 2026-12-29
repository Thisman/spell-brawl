using System.Linq;
using NUnit.Framework;

namespace SpellBrawl.Tests
{
    public sealed class NewSpellsTests
    {
        Match match;
        Player Caster => match.players[0];
        Player Target => match.players[1];
        Player Other => match.players[2];

        void Start(params string[] items)
        {
            match = Match.CreateSeeded(new[]
            {
                new Player {id="A", picks=new[] {"slap","sheep","anvil","dance"}},
                new Player {id="B", picks=new[] {"blink","rush","veil","juggernaut"}.Concat(items).ToArray()},
                new Player {id="C", picks=new[] {"sheep"}}
            },42);
            Caster.x = Caster.z = Target.z = Other.x = 0;
            Target.x = 5;
            Other.z = 16;
        }

        void Cast(int slot) => match.Cast(Caster,slot,new MatchInput { ax=1, d=19 });

        void Advance(int ticks)
        {
            for (int i=0; i<ticks; ++i) match.Step();
        }

        void Restore() => match = Checkpoint.Decode(Checkpoint.Encode(match));

        void CheckBlocked(Player player)
        {
            for (int i=0; i<player.cd.Length; ++i)
            {
                double before = player.cd[i];
                match.Cast(player,i,new MatchInput { ax=1, d=5 });
                Assert.AreEqual(before,player.cd[i],player.id+" slot "+i);
            }
        }

        [TestCase(3.01,0,0)]
        [TestCase(-1,0,0)]
        [TestCase(1,1.8,0)]
        [TestCase(2,0,1.81)]
        public void SlapHitsOnlyTheForwardMeleeArc(double x, double z, double y)
        {
            Start();
            Target.x = 3;
            Other.x = x;
            Other.z = z;
            Other.y = y;
            Cast(1);
            Assert.AreEqual(6,Caster.cd[1]);
            Assert.AreEqual(105,Target.hp);
            Assert.AreEqual(28,Target.pushX);
            Assert.AreEqual(24,Target.vy);
            Assert.AreEqual(120,Other.hp);
            Assert.AreEqual(0,Other.pushX);
            var hit = match.Snapshot().events.Single(e => e.kind=="hit");
            Assert.IsTrue(hit.push);
            Assert.AreEqual("slap",hit.spell);
            Advance(15);
            Restore();
            Advance(15);
            Assert.AreEqual(12,Target.y,.001);
            Assert.Greater(Target.x,10);
        }

        [TestCase(2,16)]
        [TestCase(3,12)]
        public void TargetedSpellsRequireAnEnemyWithinNineteenMetres(int slot, int cooldown)
        {
            Start();
            Target.x = 19.01;
            Cast(slot);
            Assert.AreEqual(0,Caster.cd[slot]);
            Assert.IsEmpty(match.events);
            Target.x = 19;
            Cast(slot);
            Assert.AreEqual(cooldown,Caster.cd[slot]);
            Assert.AreEqual(slot==2,match.Snapshot().players[1].sheep);
            Assert.AreEqual(slot==3,match.zones.Any(z => z.kind=="anvil" && z.target==Target));
        }

        [Test]
        public void SheepSuppressesEquipmentAndAttacksForThreeSeconds()
        {
            Start("boots","plate","heart");
            match.Buff(Target,"boost",1);
            Cast(2);
            var state = match.Snapshot();
            Assert.IsTrue(state.players[1].sheep);
            Assert.IsFalse(state.players[0].sheep || state.players[1].boost);
            Assert.AreEqual(120,state.players[1].hp);
            Assert.AreEqual(120,state.players[1].maxHp);
            Assert.IsTrue(match.CanJump(Target));
            Assert.IsFalse(match.CanJump(Target,true));
            CheckBlocked(Target);
            for (int i=0; i<30; ++i)
            {
                match.Control(Target,new MatchInput {x=1});
                match.Step();
            }
            Assert.AreEqual(6.4*1.5,Target.vx,.001);
            Restore();
            Assert.IsFalse(Target.Has("plate"));
            match.Hit(Caster,Target,"bolt",6);
            Assert.AreEqual(114,Target.hp);
            Advance(59);
            Assert.IsTrue(match.Snapshot().players[1].sheep);
            CheckBlocked(Target);
            match.Step();
            Assert.IsFalse(match.Snapshot().players[1].sheep);
            Assert.AreEqual(150,Target.maxHp);
            Assert.AreEqual(144,Target.hp);
            Assert.AreEqual(0,Target.healed);
            Assert.IsTrue(Target.Has("boots") && Target.Has("plate") && Target.Has("heart"));
            match.Hit(Caster,Target,"bolt",6);
            Assert.AreEqual(144-6*.85,Target.hp,.001);
            match.Cast(Target,0,new MatchInput { ax=1 });
            Assert.Greater(Target.cd[0],0);
        }

        [TestCase(135)]
        [TestCase(70)]
        public void SheepRestoresOnlySuspendedHealthAfterRefresh(int initial)
        {
            Start("heart","feather","plume");
            Target.hp = initial;
            Cast(2);
            Advance(30);
            match.Control(Target,new MatchInput { jump=true });
            match.Step();
            Assert.Greater(Target.y,0);
            Assert.IsFalse(match.CanJump(Target));
            Assert.IsFalse(match.Snapshot().players[1].boost);
            match.Hit(Caster,Target,"bolt",6);
            Other.x = 10;
            Other.z = 0;
            match.Cast(Other,1,new MatchInput { ax=-1 });
            Restore();
            Advance(89);
            Assert.IsTrue(match.Snapshot().players[1].sheep);
            match.Step();
            Assert.AreEqual(initial-6,Target.hp);
            Assert.AreEqual(150,Target.maxHp);
            Assert.AreEqual(0,Target.healed);
        }

        [Test]
        public void DanceLocksCasterAndNearbyEnemiesForFourSeconds()
        {
            Start();
            Target.x = 15;
            Other.z = 15.01;
            Cast(4);
            var state = match.Snapshot();
            Assert.AreEqual(40,Caster.cd[4]);
            Assert.AreEqual(15,state.events.Single(e => e.kind=="burst" && e.spell=="dance").r);
            Assert.IsTrue(state.players[0].dance && state.players[1].dance);
            Assert.IsFalse(state.players[2].dance);
            Other.z = 10;
            foreach (var player in new[] {Caster,Target})
            {
                CheckBlocked(player);
                match.Control(player,new MatchInput {x=1, jump=true});
            }
            Advance(60);
            Assert.AreEqual(0,Caster.x);
            Assert.AreEqual(15,Target.x);
            Assert.AreEqual(0,Caster.jumped+Target.jumped);
            Restore();
            match.Shove(Other,Target,"push",1,0);
            Advance(59);
            Assert.Greater(Target.x,15);
            state = match.Snapshot();
            Assert.IsTrue(state.players[0].dance && state.players[1].dance);
            Assert.IsFalse(state.players[2].dance || match.CanJump(Target) || match.CanJump(Caster));
            match.Step();
            state = match.Snapshot();
            Assert.IsFalse(state.players.Any(p => p.dance));
            Assert.IsTrue(match.CanJump(Target) && match.CanJump(Caster));
            match.Cast(Target,2,new MatchInput());
            Assert.Greater(Target.cd[2],0);
        }

        [Test]
        public void AnvilFollowsOneTargetAndStunsAfterTheWarning()
        {
            Start();
            Cast(3);
            Advance(15);
            Restore();
            match.Cast(Target,1,new MatchInput { ax=1, d=7 });
            Other.x = Target.x;
            Other.z = Target.z;
            Advance(29);
            var state = match.Snapshot();
            var zone = state.zones.Single();
            Assert.AreEqual("anvil",zone.kind);
            Assert.AreEqual(Target.id,zone.target);
            Assert.AreEqual(1.5,zone.duration);
            Assert.AreEqual(12,zone.x);
            Assert.IsFalse(state.players[1].stun);
            match.Step();
            state = match.Snapshot();
            Assert.IsEmpty(state.zones);
            Assert.IsTrue(state.players[1].stun);
            Assert.IsFalse(state.players[2].stun);
            Assert.AreEqual(120,Target.hp);
            Assert.AreEqual(12,state.events.Single(e => e.kind=="burst" && e.spell=="anvil").x);
            Restore();
            Advance(59);
            Assert.IsTrue(match.Snapshot().players[1].stun);
            CheckBlocked(Target);
            match.Step();
            Assert.IsFalse(match.Snapshot().players[1].stun);
        }

        [TestCase("phase")]
        [TestCase("sanctuary")]
        public void DanceAlwaysIncludesItsCasterButRespectsEnemyProtection(string effect)
        {
            Start();
            match.Buff(Caster,effect,1);
            match.Buff(Target,effect,1);
            Cast(4);
            Assert.IsTrue(match.Active(Caster,"dance"));
            Assert.IsFalse(match.Active(Target,"dance"));
        }

        [Test]
        public void RejoiningClientSeesOverlappingControlAndPendingImpact()
        {
            Start("heart","boots","potion");
            Cast(2);
            Cast(3);
            Cast(4);
            Advance(30);
            var client = new Prediction(Target.id);
            MatchState Connect()
            {
                client.Accept(Checkpoint.Encode(match),match.time,match.time);
                return client.Render(match.time,Match.Tick);
            }
            var frame = Connect();
            var sheep = frame.players.Single(p => p.id==Target.id);
            Assert.IsTrue(sheep.sheep && sheep.dance);
            Assert.AreEqual(120,sheep.maxHp);
            Assert.AreEqual(Target.id,frame.zones.Single().target);
            Assert.AreEqual(.5,frame.zones.Single().left,.001);
            Advance(16);
            frame = Connect();
            Assert.IsEmpty(frame.zones);
            Assert.IsTrue(frame.players.Single(p => p.id==Target.id).stun);
            Advance(75);
            var hero = Connect().players.Single(p => p.id==Target.id);
            Assert.IsFalse(hero.sheep || hero.stun || hero.dance);
            Assert.AreEqual(150,hero.hp);
        }

        [TestCase("phase")]
        [TestCase("sanctuary")]
        public void AnvilChecksProtectionAtImpact(string protection)
        {
            Start();
            Cast(3);
            Advance(44);
            match.Buff(Target,protection,1);
            match.Step();
            Assert.IsEmpty(match.zones);
            Assert.IsFalse(match.Snapshot().players[1].stun);
        }
    }
}
