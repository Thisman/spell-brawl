using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace SpellBrawl.Tests
{
    // SBR1 inputs from the pre-migration game. The original five free-for-all
    // cases and the cases converted to free-for-all with a65b7b6 retain all
    // inputs. The 33 recordings affected by stronger bolts were replayed with
    // 254a3f4 changing only bolt force from 3.8 to 6.
    // SBR1: case count, then (label, compressed length, gzip payload) per match.
    // Every payload starts with a roster and seed. Each tick stores external
    // fixture edits and controller commands followed by the expected snapshot.
    // Only the inputs go into Match. Expected physics never feed the next tick.
    internal sealed class CombatReplay
    {
        BinaryReader data;
        int tick;

        public static IEnumerable<(string name, long offset, int size)> Cases(string fileName)
        {
            using var index = new BinaryReader(File.OpenRead(fileName));
            if (index.ReadUInt32() != 0x31524253 || index.ReadInt32() != 227)
                throw new InvalidDataException("Invalid combat recording");
            for (int i=0; i<227; ++i)
            {
                string name = index.ReadString();
                int size = index.ReadInt32();
                yield return (name, index.BaseStream.Position, size);
                index.BaseStream.Seek(size, SeekOrigin.Current);
            }
        }

        string Text() => data.ReadString();
        int Count() => data.ReadByte();
        int Int() => data.ReadInt32();
        double Number() => data.ReadDouble();
        bool Flag() => data.ReadBoolean();
        string[] List()
        {
            var values = new string[Count()];
            for(int i=0; i<values.Length; ++i) values[i]=Text();
            return values;
        }

        // Share the same field-by-field verifier between Unity and the CLI.
        void Fail(string key, object expected, object actual) =>
            throw new InvalidDataException($"Step {tick}, {key}: expected {expected}, got {actual}");

        void Check(string value, string key)
        {
            string expected=Text();
            if ((value ?? "") != expected) Fail(key,expected,value);
        }
        void Check(double value, string key)
        {
            double expected=Number();
            if (!(Math.Abs(expected-value)<=1e-8)) Fail(key,expected,value);
        }
        void Check(bool value, string key)
        {
            bool expected=Flag();
            if (expected!=value) Fail(key,expected,value);
        }
        void Size(int length, string key)
        {
            int expected=Int();
            if (expected!=length) Fail(key,expected,length);
        }
        void Position(Point p) { Check(p.x,"x"); Check(p.y,"y"); Check(p.z,"z"); }
        void Cooldowns(Fighter p)
        {
            for(int i=0; i<5; ++i) Check(p.cd[i],"cooldown");
        }

        public int Run(string fileName, long offset, int size)
        {
            using var file = new BinaryReader(File.OpenRead(fileName));
            file.BaseStream.Position=offset;
            using var stream = new GZipStream(new MemoryStream(file.ReadBytes(size)),CompressionMode.Decompress);
            using var reader = new BinaryReader(new BufferedStream(stream,65536));
            data=reader;
            string mode=Text(), map=Text();
            long seed=data.ReadInt64();
            var roster=new Player[Count()];
            for(int i=0;i<roster.Length;++i)
            {
                string id=Text(), name=Text();
                Size(0,"reserved roster field");
                roster[i]=new Player { id=id, name=name, skin=Int(), outfit=Int(), bot=Flag(), picks=List() };
            }
            var match=new Match(roster,mode,()=>.5,map);
            if (seed>=0) match.seed=(uint)seed;
            int steps=Int();
            for(tick=1;tick<=steps;++tick)
            {
                double dt=Number();
                for(int n=Count();n>0;--n)
                {
                    var p=match.players[Count()];
                    int key=Count();
                    if (key==0) p.x=Number();
                    else if(key==1) p.z=Number();
                    else p.hp=Number();
                }
                for(int n=Count();n>0;--n)
                {
                    string id=Text();
                    int command=Count();
                    if (command==3) match.Remove(id);
                    else if (command!=0) match.SetBot(id,command==2);
                    else match.Input(id,new MatchInput { x=Number(),z=Number(),ax=Number(),az=Number(),d=Number(),
                        jump=Flag(),cast=Int(),seq=Int() });
                }
                match.Step(dt);
                Verify(match.Snapshot(),roster,match);
                foreach(var p in match.players)
                {
                    Position(p); Check(p.hp,"health"); Check(p.vx,"vx"); Check(p.vy,"vy"); Check(p.vz,"vz");
                    Check(p.walkX,"walkX"); Check(p.walkZ,"walkZ"); Check(p.pushX,"pushX"); Check(p.pushZ,"pushZ");
                    Check(p.shield,"shield"); Cooldowns(p);
                }
            }
            if (data.BaseStream.ReadByte()!=-1) throw new InvalidDataException("Unexpected trailing replay data");
            return steps;
        }

        void Verify(MatchState state, Player[] roster, Match match)
        {
            Check(state.map,"map"); Check(state.time,"time"); Check(state.radius,"radius");
            Check(state.winner!=null,"result");
            if(state.winner!=null)
            {
                Check(state.winner.id,"winner"); Check(state.winner.name,"name");
                Size(0,"reserved result field");
            }
            Size(state.players.Length,"players");
            for (int i=0;i<state.players.Length;i++)
            {
                var p=state.players[i];
                Position(p); Check(p.id,"player"); Check(p.name,"name");
                int count=Count();
                if(count!=p.picks.Length) Fail("loadout length",count,p.picks.Length);
                foreach(string id in p.picks) Check(id,"pick");
                // Every SBR1 roster predates hero selection. Verify the recorded
                // cosmetics against that roster and the migrated pair independently.
                Check(roster[i].skin,"legacy skin"); Check(roster[i].outfit,"legacy outfit");
                if (p.skin!=3) Fail("skin",3,p.skin);
                if (p.outfit!=170) Fail("outfit",170,p.outfit);
                Check(0,"reserved player field"); Check(p.kills,"kills");
                Check(p.vx,"vx"); Check(p.vz,"vz"); Check(p.ax,"aim X"); Check(p.az,"aim Z");
                Check(p.hp,"hp"); Check(p.maxHp,"max hp"); Check(p.healed,"healing"); Check(p.shield,"shield"); Cooldowns(p);
                Check(p.alive,"alive"); Check(p.bot,"bot"); Check(p.outside,"outside"); Check(p.haste,"haste");
                Check(p.slow,"slow"); Check(p.phase,"phase"); Check(p.ice,"ice"); Check(p.stun,"stun");
                Check(p.silence,"silence");
                // SBR1 used the root bit for both snares and hook movement locks.
                Check(p.root || match.Active(match.players[i],"hook"),"root");
                Check(p.reflect,"reflect"); Check(p.rage,"rage");
            }
            Size(state.shots.Length,"projectiles");
            foreach(var s in state.shots)
            {
                Position(s); Check(s.owner,"owner"); Check(s.kind,"kind"); Check(s.spell,"spell"); Check(s.color,"colour");
                Check(s.id,"id"); Check(s.r,"radius"); Check(s.vx,"vx"); Check(s.vz,"vz");
            }
            Size(state.zones.Length,"zones");
            foreach(var z in state.zones)
            {
                Position(z); Check(z.owner,"owner"); Check(z.kind,"kind"); Check(z.spell,"spell"); Check(z.color,"colour");
                Check(z.id,"id"); Check(z.r,"radius"); Check(z.target,"target"); Check(z.left,"remaining time");
                Check(z.duration,"duration"); Check(z.x2,"end X"); Check(z.z2,"end Z");
            }
            Size(state.events.Length,"events");
            foreach(var e in state.events)
            {
                Position(e); Check(e.kind,"kind"); Check(e.color,"colour"); Check(e.owner,"owner"); Check(e.target,"target");
                Check(e.spell,"spell"); Check(e.strike,"strike"); Check(e.seq,"sequence"); Check(e.x2,"end X");
                Check(e.y2,"end Y"); Check(e.z2,"end Z"); Check(e.r,"radius"); Check(e.amount,"amount"); Check(e.damage,"damage");
                Check(e.applied,"applied"); Check(e.blocked,"blocked"); Check(e.push,"push");
            }
        }
    }
}
