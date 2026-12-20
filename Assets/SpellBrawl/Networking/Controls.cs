using System;
using System.Collections.Generic;
using static System.Math;

namespace SpellBrawl
{
    [Serializable]
    public sealed class ControlFrame
    {
        public long n;
        public int round;
        public double x,z,ax,az,d;
        public MatchInput[] actions;

        static double Limit(double v,double min=-1,double max=1)
            => double.IsNaN(v) || double.IsInfinity(v) ? 0 : Max(min,Min(max,v));

        public static ControlFrame Create(long n,int round,MatchInput move,IList<MatchInput> history)
        {
            if (n<=0 || n>9007199254740991L || round<=0 || history==null) return null;
            var actions=new List<MatchInput>(5);
            for (int i=Max(0,history.Count-5);i<history.Count;i++)
            {
                var a=history[i];
                if (a==null || a.seq<=0 || a.cast < -1 || a.cast>4) continue;
                actions.Add(new MatchInput { seq=a.seq,jump=a.jump,cast=a.cast,
                    ax=Limit(a.ax),az=Limit(a.az),d=Limit(a.d,1,36) });
            }
            return new ControlFrame { n=n,round=round,x=Limit(move.x),z=Limit(move.z),
                ax=Limit(move.ax),az=Limit(move.az),d=Limit(move.d,1,36),actions=actions.ToArray() };
        }

        // Restrict both relayed and direct packets to the same fields. Identity
        // belongs to the connection; no position, combat or health is imported.
        public ControlFrame Validate(int expectedRound) =>
            round!=expectedRound ? null : Create(n,round,Movement(),actions);

        public MatchInput Movement() => new MatchInput { x=x,z=z,ax=ax,az=az,d=d };
    }

    [Serializable] public sealed class MotionTap { public double x,z; public long cursor; }
    [Serializable] public sealed class MovementPacket { public double x,z,ax,az,d; public MotionTap tap; }
    [Serializable] public sealed class Acknowledgment { public string id; public int seq; }

    public sealed class Steering
    {
        readonly List<(double x,double z,double at)> changes = new List<(double,double,double)>();
        double sent;
        bool held;

        public Steering(double now=0)
        {
            changes.Add((0,0,now));
            sent=now;
        }

        public void Record(double x,double z,double now)
        {
            double length=Max(1,Maps.Hypot(x,z));
            x/=length; z/=length;
            var last=changes[changes.Count-1];
            if (last.x!=x || last.z!=z) changes.Add((x,z,now));
            while (changes.Count>1 && changes[1].at<now-1.1) changes.RemoveAt(0);
        }

        public (double x,double z) Integral(double start,double end)
        {
            double x=0,z=0;
            for (int i=changes.Count-1;i>=0 && end>start;i--)
            {
                var p=changes[i];
                if (p.at>=end) continue;
                double length=end-Max(start,p.at);
                x+=p.x*length; z+=p.z*length;
                end=p.at;
            }
            return (x,z);
        }

        public (double x,double z) Packet(double end)
        {
            double start=Max(sent,end-.5);
            sent=end;
            var last=changes[changes.Count-1];
            bool wasHeld=held;
            held=last.x!=0 || last.z!=0;
            if (held || wasHeld || end<=start) return (last.x,last.z);
            // Only a tap fully contained between two sends needs integration.
            var (x,z)=Integral(start,end);
            return (x/(end-start),z/(end-start));
        }
    }
}
