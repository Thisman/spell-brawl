using System.Text;
using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

using System.Text.RegularExpressions;
using System.Globalization;

namespace SpellBrawl.Server
{
    // Private seat state never appears in the room summary or in the simulation.
    sealed class Member
    {
        public string id,name,lastAction;
        public int skin,outfit,team,seq;
        public bool bot,direct,online=true;
        public long cursor;
        public double packetAt,seen,deadline;
        public Controls input=new();
        public List<string> picks=new();
        public string[] choices=Array.Empty<string>();

        public Member Copy()
        {
            var copy=(Member)MemberwiseClone();
            copy.picks=new List<string>(picks);
            return copy;
        }

        public void Offer(double at)
        {
            if (picks.Count>=DraftRules.PickCount) { choices=Array.Empty<string>(); deadline=0; return; }
            choices=DraftRules.Offer(picks,new Random(Guid.NewGuid().GetHashCode()));
            deadline=at+20;
        }

        public void Accept(JToken m,double now)
        {
            long next=m.Cursor();
            if (next<=input.cursor && !(next==0 && input.cursor==0 && now>=seen)) return;
            input=Controls.Read(m);
            seen=Math.Max(seen,now);
        }

        public void Control(Match match,double now)
        {
            bool accepting=online && now-seen<=.5 && match!=null && match.winner==null;
            foreach (var action in input.actions)
            {
                // Acknowledging a stale packet must not re-fire a cast on reconnect.
                if (action.seq<=seq) continue;
                seq=action.seq;
                if (accepting) match.Input(id,action);
            }
            if (!online || match==null) return;
            var move=accepting && input.move!=null ? input.move : new MatchInput();
            if (accepting && input.cursor>0)
            {
                if (input.tapCursor>cursor && move.x==0 && move.z==0)
                    move=new MatchInput { ax=move.ax, az=move.az, d=move.d, x=input.tapX, z=input.tapZ };
                cursor=input.cursor;
                packetAt=seen;
            }
            match.Input(id,move);
        }

        public Player Actor() => new()
        {
            id=id,name=name,skin=skin,outfit=outfit,team=team,bot=bot,picks=picks.ToArray()
        };

        public Seat Summary() => new()
        {
            id=id,name=name,skin=skin,outfit=outfit,team=team,bot=bot,direct=direct,online=online,ready=picks.Count
        };
    }

    sealed class EventRow
    {
        public int rev;
        public BattleEvent[] events;
    }

    sealed class Signal
    {
        public int serial;
        public string from,to,nonce;
        public double sent;
        public JToken data;
    }

    sealed class Room
    {
        public string code,host,phase="lobby",mode="ffa";
        public double touched,startAt,tickAt;
        public bool fill=true;
        public int rev,round,signalSerial;
        public List<Member> players=new();
        public List<EventRow> history=new();
        public List<Signal> mail=new();
        public MatchState last;

        // Only a committed room's owner advances this instance. Protocol 2 and
        // the disk format still expose the same checkpoint string. All readers
        // of a revision share one encoding, including background persistence.
        Match battle;
        string encoded;
        public string checkpoint
        {
            get => encoded ??= battle==null ? null : Checkpoint.Encode(battle);
            set { encoded=value; battle=null; }
        }

        Match Battle => battle ??= encoded==null ? null : Checkpoint.Decode(encoded);

        // Commands may be rejected after Advance. Isolate their state from the
        // committed battle and detach copies handed to the disk writer.
        public Room Copy()
        {
            var copy=(Room)MemberwiseClone();
            copy.checkpoint=checkpoint;
            copy.players=players.Select(p=>p.Copy()).ToList();
            copy.history=new List<EventRow>(history);
            copy.mail=new List<Signal>(mail);
            return copy;
        }

        public Member Human(string id) => players.Find(p=>p.id==id && !p.bot);
        public SoloRoom View(Member p,double now) => new()
        {
            code=code,host=host,phase=phase,mode=mode,fill=fill,quick=false,map=last?.map??Maps.Default,
            players=players.Select(x=>x.Summary()).ToArray(),
            picks=p.picks.ToArray(),choices=p.choices,step=p.picks.Count,
            left=Math.Max(0,(phase=="draft" ? p.deadline : phase=="countdown" ? startAt : 0)-now)
        };

        static void Require(bool ok,string key)
        {
            if (!ok) throw new Rule(key);
        }

        Member Add(string id,string name,int skin,int outfit,bool bot,double now)
        {
            var seat=new Member
            {
                id=id,name=name,skin=skin,outfit=outfit,bot=bot,seen=now,
                team=mode=="teams" ? players.Count(p=>p.team==1)*2>players.Count ? 2 : 1 : 0
            };
            players.Add(seat);
            return seat;
        }

        static string CleanName(string value)
        {
            // Count Unicode scalar values rather than UTF-16 code units.
            var text=new StringBuilder();
            try { value=value.Normalize(); }
            catch (ArgumentException) { return ""; }
            for (int i=0;i<value.Length;)
            {
                int length=char.IsSurrogatePair(value,i) ? 2 : 1;
                var category=CharUnicodeInfo.GetUnicodeCategory(value,i);
                if (value[i] is not ('<' or '>') && category is not
                    (UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.PrivateUse or
                     UnicodeCategory.OtherNotAssigned or UnicodeCategory.Surrogate))
                    text.Append(value,i,length);
                i+=length;
            }
            string clean=Regex.Replace(text.ToString().Trim(),@"\s+"," ");
            int end=0;
            for (int i=0;i<16 && end<clean.Length;i++) end+=char.IsSurrogatePair(clean,end) ? 2 : 1;
            return clean.Substring(0,end);
        }

        public Member Join(string id,JToken m,double now)
        {
            Require(phase=="lobby","error.battleStarted");
            Require(players.Count<10,"error.roomFull");
            string name=CleanName(m.Str("name")??"");
            Require(name.Length>0,"error.nameRequired");
            if (players.Count==0)
            {
                host=id;
                mode=m.Str("mode")=="teams" ? "teams" : "ffa";
                fill=m.Flag("fill",true);
            }
            int outfit=m.Integer("outfit");
            var p=Add(id,name,Math.Clamp(m.Integer("skin"),0,5),outfit is >=0 and <64 ? outfit : 0,false,now);
            p.direct=m.Flag("direct");
            p.Accept(m,now);
            return p;
        }

        void Start(double now)
        {
            if (fill)
            {
                var names=new Queue<string>(Cards.BotNames.Except(players.Select(p=>p.name)));
                int i=0;
                while (players.Count<10)
                {
                    string id="bot-"+(++i);
                    int index=players.Count;
                    Add(id,names.Count>0 ? names.Dequeue() : "Бот "+(index+1),index%6,index*23%64,true,now);
                }
            }
            var random=new Random(Guid.NewGuid().GetHashCode());
            phase="draft";
            round++;
            foreach (var p in players)
            {
                p.picks.Clear();
                p.Offer(now);
                while (p.bot && p.choices.Length!=0)
                {
                    p.picks.Add(p.choices[random.Next(3)]);
                    p.Offer(now);
                }
            }
        }

        void Snapshot(Match match)
        {
            last=match.Snapshot();
            encoded=null;
            battle=last.winner==null ? match : null;
            if (last.winner!=null) phase="results";
        }

        void Ready(double now)
        {
            if (players.Any(p=>p.picks.Count!=DraftRules.PickCount)) return;
            var match=Match.CreateSeeded(players.Select(p=>p.Actor()).ToArray(),
                BitConverter.ToUInt32(Guid.NewGuid().ToByteArray(),0),mode);
            foreach (var p in players) if (!p.online) match.SetBot(p.id,true);
            phase="countdown";
            startAt=tickAt=now+3;
            Snapshot(match);
        }

        void Elect(double now)
        {
            var current=Human(host);
            if (current!=null && (current.online || now-current.seen<8)) return;
            host=players.Find(p=>!p.bot && p.online)?.id ?? current?.id ?? players.Find(p=>!p.bot)?.id;
        }

        public void Apply(Member p,string action,JToken m,double now)
        {
            bool lobby=phase=="lobby";
            if (action is "start" or "settings" or "lobby") Require(host==p.id,"error.hostOnly");
            switch (action)
            {
                case "leave":
                    players.Remove(p);
                    mail.RemoveAll(s=>s.to==p.id || s.from==p.id);
                    Elect(now);
                    if (host==null) return;
                    if (phase=="draft") Ready(now);
                    else if (Battle is Match match)
                    {
                        match.Remove(p.id);
                        Snapshot(match);
                    }
                    return;
                case "team":
                    int team=m.Integer("team");
                    Require(lobby && mode=="teams" && team is 1 or 2,"error.switchTeam");
                    Require(players.Count(q=>q!=p && q.team==team)<5,"error.teamFull");
                    p.team=team;
                    break;
                case "direct":
                    Require(lobby,"error.lobbyOnly");
                    p.direct=m.Flag("direct");
                    break;
                case "settings":
                    Require(lobby,"error.lobbyOnly");
                    Require(m.Field("mode")==null ||
                        m.Str("mode") is "ffa" or "teams","error.mode");
                    Require(m.Field("fill")?.Type is null or JTokenType.Boolean,"error.bots");
                    Require(m.Field("map")==null || m.Str("map")==Maps.Default,"error.map");
                    fill=m.Flag("fill",fill);
                    if (m.Str("mode") is string changed && changed!=mode)
                    {
                        mode=changed;
                        for (int i=0;i<players.Count;i++) players[i].team=mode=="teams" ? i%2+1 : 0;
                    }
                    break;
                case "start":
                    Require(lobby,"error.roundStarted");
                    Require(fill || mode!="teams" || players.Count==10,"error.teamsIncomplete");
                    Require(fill || players.Count>=2,"error.needPlayers");
                    Start(now);
                    break;
                case "pick":
                    Require(phase=="draft" && m.Integer("step",-1)==p.picks.Count &&
                        p.choices.Contains(m.Str("id")) && p.deadline>now,"error.pick");
                    p.picks.Add(m.Str("id"));
                    p.Offer(now);
                    Ready(now);
                    break;
                case "lobby":
                    Require(phase=="results","error.roundInProgress");
                    players.RemoveAll(q=>q.bot);
                    foreach (var q in players) { q.picks.Clear(); q.choices=Array.Empty<string>(); q.deadline=0; }
                    phase="lobby";
                    checkpoint=null;
                    last=null;
                    startAt=tickAt=0;
                    mail.Clear();
                    break;
                default: throw new Rule("error.command");
            }
            p.seen=now;
            p.online=true;
        }

        public bool Due(double now)
        {
            if (phase=="play") return DueSteps(now)>0;
            if (phase=="countdown") return now>=startAt;
            if (phase=="draft")
                foreach (var p in players)
                    if (p.choices.Length!=0 && p.deadline<=now) return true;
            return false;
        }

        int DueSteps(double now) => Math.Max(0,(int)Math.Floor((now-tickAt)/Match.Tick+.0001));

        public void Advance(double now)
        {
            foreach (var p in players) if (!p.bot) p.online=now-p.seen<3;
            bool active=players.Any(p=>!p.bot && p.online);
            if (active && phase is "lobby" or "results") players.RemoveAll(p=>!p.bot && now-p.seen>=90);
            Elect(now);
            if (phase=="draft")
            {
                double lastPick=0;
                foreach (var p in players) while (p.choices.Length>0 && p.deadline<=now)
                {
                    lastPick=Math.Max(lastPick,p.deadline);
                    p.picks.Add(p.choices[0]);
                    p.Offer(p.deadline);
                }
                if (lastPick>0) Ready(lastPick);
            }
            if (phase=="countdown" && now>=startAt) phase="play";
            var match=Battle;
            if (match==null)
            {
                foreach (var p in players) if (!p.bot) p.Control(null,now);
                return;
            }
            bool changed=false;
            foreach (var p in players)
            {
                if (p.bot) continue;
                var actor=Array.Find(match.players,x=>x.id==p.id);
                if (actor!=null && actor.bot==p.online)
                {
                    match.SetBot(p.id,!p.online);
                    changed=true;
                }
            }
            // Keep the fractional remainder. Only the last three ticks may use fresh
            // controls, even after a long pause between authoritative requests.
            int due=DueSteps(now);
            int steps=Math.Min(due,60);
            tickAt+=due*Match.Tick;
            for (int i=3;i<steps && match.winner==null;i++) match.Step();
            foreach (var p in players) if (!p.bot) p.Control(phase=="play" ? match : null,now);
            for (int i=0;i<Math.Min(3,steps) && match.winner==null;i++) match.Step();
            if (steps>0 || changed || match.winner!=null) Snapshot(match);
            else if (phase=="play") encoded=null;
        }
    }
}
