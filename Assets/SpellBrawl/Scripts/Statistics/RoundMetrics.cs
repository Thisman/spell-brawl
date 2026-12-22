using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static System.Math;

namespace SpellBrawl
{
    [Serializable]
    public sealed class SkillTotals
    {
        public string card;
        public int casts,hits,kills,pushes;
        public double damage;
    }

    // Only catalogue keys, fixed tags and counts may leave the client.
    [Serializable]
    public sealed class RoundReport
    {
        public string goal,mode,map,phase,outcome="left";
        public bool solo;
        public int version=1,humans,bots,place,kills,deaths,pushes,jumps;
        public double duration,survival,outside,damage,taken,lava,healing;
        public int ping,p95,jitter,directPing,directP95,fps,samples,directSamples,directPct;
        public string[] picks=Array.Empty<string>();
        public List<string> offers=new List<string>();
        public List<SkillTotals> skills=new List<SkillTotals>();
    }

    [Serializable]
    public sealed class DraftChoice
    {
        public string goal="sb_pick",card;
        public int step;
        public double seconds;
        public string[] offers;
    }

    [Serializable]
    public sealed class RoundMetrics
    {
        [NonSerialized] string playerId;
        public RoundReport report=new RoundReport();
        [SerializeField] double lastTime=-1;
        [SerializeField] bool outside;
        [SerializeField] List<int> server=new List<int>(),direct=new List<int>(),fps=new List<int>();
        [SerializeField] int links,possible,choosing=-1;
        [SerializeField] double started;
        [SerializeField] string[] offered=Array.Empty<string>();

        public static bool Card(string key) => Array.Exists(Cards.All,card=>card.id==key);
        static int Rounded(double value) => (int)Floor(value+.5);
        static int Mean(List<int> values) => values.Count==0 ? 0 : Rounded(values.Average());
        static int Percentile(List<int> values) => values.Count==0 ? 0 : values.OrderBy(x=>x).ElementAt((int)Ceiling(.95*values.Count)-1);
        static void Sample(List<int> values,double n)
        {
            if(n>0 && n<=1e7 && values.Count<512) values.Add(Rounded(n));
        }

        public DraftChoice Room(SoloRoom room,string id,bool solo,double now)
        {
            playerId=id;
            var r=report;
            r.mode=room.mode=="teams"?"teams":"ffa";
            r.map=room.map=="isles" || room.map=="ruins" ? room.map : "arena";
            r.solo=solo || room.quick;
            if(string.IsNullOrEmpty(r.phase) || r.phase=="draft")
            {
                r.bots=room.players.Count(p=>p!=null && p.bot);
                r.humans=room.players.Length-r.bots;
            }
            r.phase=room.phase;
            DraftChoice pick=null;
            if(room.picks!=null && room.picks.Length!=r.picks.Length)
                r.picks=room.picks.Where(Card).Take(7).ToArray();
            if(room.step!=choosing && choosing>=0)
            {
                if(r.picks.Length>choosing && offered.Length>0)
                    pick=new DraftChoice { card=r.picks[choosing],step=choosing+1,offers=offered,
                        seconds=Rounded(10*Min(20,Max(0,now-started)))/10d };
                choosing=-1;
            }
            if(r.phase=="draft" && room.step>=0 && room.step<7 && choosing!=room.step)
            {
                choosing=room.step;
                started=now-20+Min(20,Max(0,room.left));
                offered=(room.choices ?? Array.Empty<string>()).Where(Card).Take(3).ToArray();
                r.offers.AddRange(offered);
            }
            return pick;
        }

        public bool Frame(MatchState state)
        {
            var r=report;
            if(string.IsNullOrEmpty(r.phase) || r.outcome!="left" || !double.IsFinite(state.time) || state.time<lastTime)return false;
            var me=Array.Find(state.players,p=>p.id==playerId);
            if(me==null)return false;
            if(state.time>lastTime)
            {
                double dt=lastTime<0 ? 0 : state.time-lastTime;
                if(outside && r.deaths==0 && dt<=1)r.outside+=dt;
                outside=me.outside;
                lastTime=r.duration=state.time;
                if(r.deaths==0)
                {
                    r.survival=state.time;
                    if(!me.alive)
                    {
                        r.deaths=1;
                        if(r.mode=="ffa")r.place=1+state.players.Count(p=>p.alive);
                    }
                }
                r.kills=me.kills;
                foreach(var e in state.events??Array.Empty<BattleEvent>())
                {
                    if(e.predicted) continue;
                    double amount=e.applied>0 || e.blocked>0 ? e.applied : e.damage;
                    if(e.kind=="hit" && e.target==playerId)
                    {
                        r.taken+=amount;
                        if(string.IsNullOrEmpty(e.owner)) r.lava+=amount;
                    }
                    if(e.owner!=playerId)continue;
                    if(e.kind=="jump")++r.jumps;
                    if(e.kind=="heal")r.healing+=e.applied>0?e.applied:e.amount;
                    if(!(e.kind is "cast" or "shoot" or "hit" or "death") || !Card(e.spell) || Cards.IndexOf(e.spell)>=Cards.ItemStart)continue;
                    var skill=r.skills.Find(s=>s.card==e.spell);
                    if(skill==null) r.skills.Add(skill=new SkillTotals { card=e.spell });
                    if(e.kind is "cast" or "shoot")++skill.casts;
                    if(e.kind=="death")++skill.kills;
                    if(e.kind=="hit")
                    {
                        r.damage+=amount;
                        skill.damage+=amount;
                        ++skill.hits;
                        if(e.push){++skill.pushes;++r.pushes;}
                    }
                }
                if(me.healed>0)r.healing=me.healed;
            }
            if(state.winner==null)return false;
            var w=state.winner;
            bool won=w.id==playerId || me.team!=0 && me.team==w.team;
            r.outcome=won ? "win" : string.IsNullOrEmpty(w.id) && w.team==0 ? "draw" : "loss";
            if(won)r.place=1;
            else if(r.outcome=="draw")r.place=0;
            else if(r.mode=="teams")r.place=2;
            return true;
        }

        public void Network(int rtt,int peerRtt,int connected,int total,double rate)
        {
            if(report.phase!="play" || report.outcome!="left")return;
            Sample(fps,rate);
            if(report.solo)return;
            Sample(server,rtt);
            if(connected>0)Sample(direct,peerRtt);
            links+=Min(connected,total);
            possible+=total;
        }
        public RoundReport Summary()
        {
            var r=report;
            r.ping=Mean(server); r.p95=Percentile(server);
            int spread=0;
            for(int i=1;i<server.Count;i++)spread+=Abs(server[i]-server[i-1]);
            r.jitter=server.Count<2 ? 0 : Rounded((double)spread/(server.Count-1));
            r.directPing=Mean(direct); r.directP95=Percentile(direct); r.fps=Mean(fps);
            r.samples=server.Count; r.directSamples=direct.Count;
            r.directPct=possible>0?Rounded(links*100d/possible):0;
            return r;
        }

        public string Save() => report.solo || report.outcome!="left" || string.IsNullOrEmpty(report.phase) ? null : JsonUtility.ToJson(this);
        public static RoundMetrics Restore(string saved)
        {
            if(string.IsNullOrEmpty(saved) || saved.Length>32768)return null;
            try
            {
                var m=JsonUtility.FromJson<RoundMetrics>(saved);
                var r=m?.report;
                if(r==null || r.version!=1 || r.solo || r.outcome!="left" || !(r.phase is "draft" or "countdown" or "play"))return null;
                if(r.picks==null || r.picks.Length>7 || !r.picks.All(Card) || r.offers==null || r.offers.Count>21 || !r.offers.All(Card)
                    || r.skills==null || !r.skills.All(s=>s!=null && Card(s.card)) || m.server==null || m.direct==null || m.fps==null
                    || m.choosing < -1 || m.choosing>6 || m.offered==null || !m.offered.All(Card)) return null;
                return m;
            }
            catch(ArgumentException) { return null; }
        }
    }
}
