using System;
using System.Collections.Generic;
using System.IO;

namespace SpellBrawl
{
    // One schema shared by the authoritative process and Unity. Unlike display
    // snapshots this preserves double precision, cast order, hit ledgers,
    // references between players and the PRNG cursor. No client sends a checkpoint.
    public static class Checkpoint
    {
        public static string Encode(Match match)
        {
            using var bytes = new MemoryStream(8192);
            using var writer = new BinaryWriter(bytes);
            new Codec(writer,null).Transfer(match);
            writer.Flush();
            return Convert.ToBase64String(bytes.GetBuffer(),0,(int)bytes.Length);
        }

        public static Match Decode(string data)
        {
            if (string.IsNullOrEmpty(data) || data.Length>4*1024*1024) throw new InvalidDataException("Checkpoint size");
            using var bytes = new MemoryStream(Convert.FromBase64String(data));
            using var reader = new BinaryReader(bytes);
            var match = new Codec(null,reader).Transfer(null);
            if (bytes.Position!=bytes.Length) throw new InvalidDataException("Checkpoint end");
            return match;
        }

        sealed class Codec
        {
            readonly BinaryWriter output;
            readonly BinaryReader input;
            Player[] roster;
            bool Reading => input!=null;

            public Codec(BinaryWriter writer,BinaryReader reader)
            {
                output=writer;
                input=reader;
            }

            void Field(ref int n) { if (Reading) n=input.ReadInt32(); else output.Write(n); }
            void Field(ref double n) { if (Reading) n=input.ReadDouble(); else output.Write(n); }
            void Field(ref bool b) { if (Reading) b=input.ReadBoolean(); else output.Write(b); }
            void Field(ref string s)
            {
                if (Reading) s=input.ReadBoolean() ? input.ReadString() : null;
                else { output.Write(s!=null); if (s!=null) output.Write(s); }
            }

            int Count(int n,int max=65535)
            {
                Field(ref n);
                if (n<0 || n>max) throw new InvalidDataException("Checkpoint count");
                return n;
            }

            void Ref(ref Player player)
            {
                if (!Reading)
                {
                    int i=player==null ? -1 : Array.IndexOf(roster,player);
                    if (i<0 && player!=null) throw new InvalidDataException("Unknown player");
                    output.Write((sbyte)i);
                    return;
                }
                int seat=input.ReadSByte();
                if (seat < -1 || seat >= roster.Length) throw new InvalidDataException("Checkpoint seat");
                player=seat<0 ? null : roster[seat];
            }

            void Position(Point p) { Field(ref p.x); Field(ref p.y); Field(ref p.z); }

            // Preserve the v1 offsets used by existing FFA clients. Non-zero
            // values belong to a discontinued ruleset and cannot be resumed.
            void ReservedSeatField()
            {
                int value=0;
                Field(ref value);
                if (value!=0) throw new InvalidDataException("Unsupported checkpoint roster");
            }

            void TransferPlayer(Player p)
            {
                Field(ref p.id); Field(ref p.name);
                Field(ref p.skin); Field(ref p.outfit); ReservedSeatField(); Field(ref p.kills);
                if (Reading) (p.outfit,p.skin)=OutfitCode.Resolve(p.outfit);
                Field(ref p.alive); Field(ref p.bot); Field(ref p.outside);
                int picks=Count(p.picks.Length,7);
                if (Reading) p.picks=new string[picks];
                for (int i=0;i<picks;i++) Field(ref p.picks[i]);
                Position(p);
                Field(ref p.hp); Field(ref p.maxHp); Field(ref p.ax); Field(ref p.az);
                Field(ref p.vx); Field(ref p.vy); Field(ref p.vz); Field(ref p.healed); Field(ref p.shield);
                for (int i=0;i<5;i++) Field(ref p.cd[i]);
                Field(ref p.walkX); Field(ref p.walkZ); Field(ref p.pushX); Field(ref p.pushZ);
                Field(ref p.moveX); Field(ref p.moveZ); Field(ref p.lastInput); Field(ref p.lastDamage);
                Field(ref p.nextTrail); Field(ref p.trailX); Field(ref p.trailZ); Field(ref p.exposure); Field(ref p.creditUntil);
                Field(ref p.shotCount); Field(ref p.jumpSeq); Field(ref p.jumped); Field(ref p.lavaOrdinal);
                Field(ref p.dotOrdinal); Field(ref p.hitOrdinal); Field(ref p.jump); Field(ref p.usedPotion);
                Field(ref p.leap); Field(ref p.creditSpell); Ref(ref p.lastHit);
                bool poisoned=p.poison!=null;
                Field(ref poisoned);
                if (poisoned)
                {
                    if (Reading) p.poison=new Poison();
                    Ref(ref p.poison.owner); Field(ref p.poison.left); Field(ref p.poison.next);
                }
                Field(ref p.ai.think); Field(ref p.ai.cast); Field(ref p.ai.ultimate); Field(ref p.ai.turn);
                int buffs=Count(p.buffs.Count,64);
                if (Reading)
                    for (int i=0;i<buffs;i++) p.buffs.Add(input.ReadString(), input.ReadDouble());
                else
                    foreach (var b in p.buffs) { output.Write(b.Key); output.Write(b.Value); }
                int casts=Count(p.casts.Count,5);
                for (int i=0;i<casts;i++)
                {
                    var a=Reading ? new MatchInput() : p.casts[i];
                    Field(ref a.x); Field(ref a.z); Field(ref a.ax); Field(ref a.az); Field(ref a.d);
                    Field(ref a.cast); Field(ref a.seq); Field(ref a.jump);
                    if (Reading) p.casts.Add(a);
                }
            }

            void TransferShot(Shot s)
            {
                Field(ref s.id); Ref(ref s.owner); Field(ref s.kind); Field(ref s.spell);
                Field(ref s.color); Field(ref s.origin); Position(s); Field(ref s.vx); Field(ref s.vz);
                Field(ref s.speed); Field(ref s.r); Field(ref s.damage); Field(ref s.force);
                Field(ref s.left); Field(ref s.bounces); Field(ref s.returning);
                int count=Count(s.hits.Count,roster.Length);
                if (Reading)
                    for (int i=0;i<count;i++)
                    {
                        Player hit=null;
                        Ref(ref hit);
                        s.hits.Add(hit,input.ReadDouble());
                    }
                else
                    foreach (var kv in s.hits)
                    {
                        var hit=kv.Key;
                        Ref(ref hit);
                        output.Write(kv.Value);
                    }
            }

            void TransferZone(Zone z)
            {
                Field(ref z.id); Ref(ref z.owner); Ref(ref z.target);
                Field(ref z.spell); Field(ref z.kind); Field(ref z.color); Field(ref z.origin);
                Position(z); Field(ref z.r); Field(ref z.duration); Field(ref z.left); Field(ref z.next);
                Field(ref z.x2); Field(ref z.z2);
                bool portal=z.inside!=null;
                Field(ref portal);
                if (!portal) return;
                int count=Count(z.inside?.Count??0,roster.Length);
                if (Reading)
                {
                    z.inside=new HashSet<Player>();
                    for (int i=0;i<count;i++) { Player p=null; Ref(ref p); z.inside.Add(p); }
                }
                else foreach (var p in z.inside) { var occupant=p; Ref(ref occupant); }
            }

            void TransferEvent(BattleEvent e)
            {
                Field(ref e.kind); Field(ref e.color); Field(ref e.owner); Field(ref e.target);
                Field(ref e.spell); Field(ref e.strike); Field(ref e.seq);
                Position(e); Field(ref e.x2); Field(ref e.y2); Field(ref e.z2);
                Field(ref e.r); Field(ref e.amount); Field(ref e.damage); Field(ref e.applied);
                Field(ref e.blocked); Field(ref e.push); Field(ref e.seen); Field(ref e.predicted);
            }

            public Match Transfer(Match m)
            {
                int version=1;
                Field(ref version);
                if (version!=1) throw new InvalidDataException("Unsupported checkpoint");
                string mode=m?.mode, map=m?.map;
                Field(ref mode); Field(ref map);
                if (mode!="ffa") throw new InvalidDataException("Unsupported checkpoint mode");
                int count=Count(m?.players.Length??0,10);
                if (count<1) throw new InvalidDataException("Missing roster");
                if (Reading)
                {
                    var blank=new Player[count];
                    for (int i=0;i<count;i++) blank[i]=new Player();
                    m=new Match(blank,mode,map:map);
                }
                roster=m.players;
                bool seeded=m.seed.HasValue;
                Field(ref seeded);
                if (seeded)
                {
                    if (Reading) m.seed=input.ReadUInt32();
                    else output.Write(m.seed.Value);
                }
                Field(ref m.time); Field(ref m.radius); Field(ref m.serial);
                bool finished=m.winner!=null;
                Field(ref finished);
                if (finished)
                {
                    if (Reading) m.winner=new Winner();
                    Field(ref m.winner.id); ReservedSeatField(); Field(ref m.winner.name);
                }
                foreach (var player in roster) TransferPlayer(player);
                int shots=Count(m.shots.Count);
                for (int i=0;i<shots;i++)
                {
                    if (Reading) m.shots.Add(new Shot());
                    TransferShot(m.shots[i]);
                }
                int zones=Count(m.zones.Count);
                for (int i=0;i<zones;i++)
                {
                    if (Reading) m.zones.Add(new Zone());
                    TransferZone(m.zones[i]);
                }
                int events=Count(m.events.Count);
                for (int i=0;i<events;i++)
                {
                    if (Reading) m.events.Add(new BattleEvent());
                    TransferEvent(m.events[i]);
                }
                return m;
            }
        }
    }
}
