using static System.Math;
using static SpellBrawl.Maps;

namespace SpellBrawl
{
    public sealed partial class Match
    {
        public void Move(Player p, double dt)
        {
            bool onGround = p.y <= 0;
            double? cold = Freeze(p);
            if (p.jump && CanJump(p)) StartJump(p,p.jumpSeq == 0 ? null : p.jumpSeq.ToString());
            p.jump = false;
            double pace = 6.4 * (p.Has("boots") ? 1.18 : 1) * (Active(p,"boost") ? 1.35 : 1)
                * (Active(p,"haste") ? 1.75 : 1) * (Active(p,"sheep") ? 1.5 : 1) * (1-(cold ?? 0));
            double steering = Active(p,"ice") ? .88 : onGround ? 13 : 7;
            double traction = 1 - Exp(-dt*steering);
            double speed = time-p.lastInput > .5 ? 0 : pace;
            if (p.leap != null && p.leap != "steered")
            {
                // Preserve the full running boost until the aimed arc has finished.
                if (Active(p,"boost")) p.buffs["boost"] += dt;
            }
            else if (!CanMove(p,cold)) p.walkX = p.walkZ = 0;
            else
            {
                p.walkX += (speed*p.moveX-p.walkX)*traction;
                p.walkZ += (speed*p.moveZ-p.walkZ)*traction;
                // Ice changes steering, but the current freeze caps voluntary
                // motion even while sliding. Pushes and pulls stay independent.
                if (cold.HasValue)
                {
                    double walking = Hypot(p.walkX,p.walkZ);
                    if (walking > pace)
                    {
                        p.walkX *= pace/walking;
                        p.walkZ *= pace/walking;
                    }
                }
            }
            p.vx = p.walkX+p.pushX;
            p.vz = p.walkZ+p.pushZ;
            p.x = Limit(p.x+p.vx*dt,-58,58);
            p.z = Limit(p.z+p.vz*dt,-58,58);
            if (map == "ruins") ResolvePillars(p);
            UpdateFields(p);
            double drag = Exp(-dt * (Active(p,"ice") ? 1.35 : 3.6));
            p.pushX *= drag;
            p.pushZ *= drag;
            p.y += (p.vy-12*dt)*dt;
            p.vy -= 24*dt;
            if (p.y <= 1e-6)
            {
                p.y = p.vy = p.jumped = 0;
                if (p.leap != null)
                {
                    p.leap = null;
                    Blast(p,"leap",p,4,16,15,9);
                }
            }
            LeaveTrail(p);
            if (p.poison != null && p.poison.next <= time+1e-6)
            {
                Hit(p.poison.owner,p,"dart",4);
                ++p.poison.next;
                if (--p.poison.left <= 0) p.poison = null;
            }
            if (!p.alive) return;
            p.outside = radius <= 0 || Hypot(p.x,p.z) > radius ||
                (map == "isles" && p.y <= 0 && IslandDistance(p.x,p.z) > 0);
            if (p.outside)
            {
                p.exposure += dt;
                if (p.exposure >= .25)
                {
                    p.exposure -= .25;
                    double dps = 12 + Max(0,time-180)*.75;
                    Hit(null,p,null,dps*.25*(p.Has("cloak") ? .6 : 1));
                }
            }
            if (time-p.lastDamage >= 6 && p.Has("moss")) Health(p,1.5*dt);
        }

        double BotRandom()
        {
            if (!seed.HasValue) return random();
            uint cursor = seed.Value;
            double value = Draw(ref cursor);
            seed = cursor;
            return value;
        }

        readonly int[] options = new int[4];
        readonly MatchInput botInput = new MatchInput();
        public void Bot(Player p)
        {
            var ai = p.ai;
            if (time < ai.think) return;
            ai.think = time+.16+BotRandom()*.18;
            var nearest = Closest(p,p,150);
            double fx = nearest?.x ?? 0, fz = nearest?.z ?? 0;
            double distance = Hypot(fx-p.x,fz-p.z);
            double radial = Hypot(p.x,p.z);
            var (inX,inZ) = Direction(-p.x,-p.z);
            var (dx,dz) = Direction(fx-p.x,fz-p.z);
            if (ai.turn == 0 || BotRandom() < .14) ai.turn = BotRandom() < .5 ? -1 : 1;
            double x = dx, z = dz;
            bool retreat = radial > radius-3;
            // Normally bots circle at 10 m. Close in briefly when a melee strike is ready.
            int slap = System.Array.IndexOf(p.picks,"slap")+1;
            bool melee = slap is > 0 and <= 4 && p.cd[slap] <= 0 && CanAct(p,slap) &&
                time >= ai.cast-1 && nearest != null && Abs(nearest.y-p.y) <= 1.8;
            if (retreat) { x = inX; z = inZ; }
            else if (distance < 16 && !(melee && distance < 8))
            {
                double advance = Limit((distance-10)/5,-.9,.9);
                x = dx*advance + dz*ai.turn*.7;
                z = dz*advance - dx*ai.turn*.7;
            }
            if (map != Default) (x,z) = SteerMap(map,p,x,z,ai.turn);
            double lead = Min(.65,distance/23)*(.2+BotRandom()*.7);
            double err = (BotRandom()-.5)*(1.15+distance*.27);
            var (ax,az) = Direction(fx-p.x+lead*(nearest?.vx ?? 0)+dz*err,fz-p.z+lead*(nearest?.vz ?? 0)-dx*err);
            double d = distance;
            int cast = -1;
            if (time >= ai.cast && nearest != null)
            {
                int count = 0;
                for (int i = 1; i <= 4; ++i)
                {
                    if (p.cd[i] > 0) continue;
                    string spell = i <= p.picks.Length ? p.picks[i-1] : null;
                    if ((spell is "dash" or "blink" or "leap" or "rush") && !retreat && distance < 8) continue;
                    if ((spell is "heal" or "rewind") && p.hp > p.maxHp*.8) continue;
                    if ((spell is "recoil" or "swap") && radial > radius-7) continue;
                    if (spell == "slap") continue;
                    if ((spell is "sheep" or "anvil") && distance > TargetRange) continue;
                    if (spell == "dance" && (distance > DanceRadius || retreat)) continue;
                    if ((spell is "repulse" or "mute" or "quake" or "tempest") && distance > 7) continue;
                    if ((spell is "scatter" or "shuffle" or "tether" or "swap" or "trail") && distance > 13) continue;
                    if (distance > 24 && !retreat && !(spell is "rush" or "dash" or "blink" or "leap" or "solar")) continue;
                    if (i == 4 && time < ai.ultimate) continue;
                    options[count++] = i;
                }
                if (melee && distance <= SlapRange)
                {
                    cast = slap;
                    ax = dx;
                    az = dz;
                }
                else if (count > 0 && (retreat || BotRandom() < .49))
                {
                    cast = options[(int)Floor(BotRandom()*count)];
                    string spell = cast <= p.picks.Length ? p.picks[cast-1] : null;
                    if (retreat && (spell is "dash" or "blink" or "leap")) { ax = inX; az = inZ; d = 10; }
                    if (spell is "sheep" or "anvil") { ax = dx; az = dz; }
                    if (spell == "heal") d = 1;
                }
                else if (distance < 25 && p.cd[0] <= 0) cast = 0;
                if (cast >= 0) ai.cast = time+1.65+BotRandom()*2.35;
            }
            // Control reads movement immediately and copies any queued cast.
            botInput.x = x;
            botInput.z = z;
            botInput.ax = ax;
            botInput.az = az;
            botInput.d = d;
            botInput.jump = BotRandom() < .04;
            botInput.cast = cast;
            Control(p,botInput);
        }
    }
}
