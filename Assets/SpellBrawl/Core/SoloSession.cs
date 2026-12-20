using System;
using System.Collections.Generic;

namespace SpellBrawl
{
    [Serializable]
    public sealed class Seat
    {
        public string id, name;
        public int skin, outfit, team, ready;
        public bool bot, direct, online = true;
    }

    [Serializable]
    public sealed class SoloRoom
    {
        public string t = "room", code = "SOLO", host = "local", mode, map = Maps.Default, phase = "draft";
        public Seat[] players = new Seat[10];
        public string[] picks = Array.Empty<string>(), choices;
        public bool fill = true, quick = true;
        public double left;
        public int step;
    }

    // Same draft, countdown and authoritative clock for Editor play and Web builds.
    public sealed class SoloSession
    {
        public readonly SoloRoom Room = new SoloRoom();
        public Match Battle { get; private set; }
        public MatchState State { get; private set; }
        public event Action<SoloRoom> RoomChanged;
        public event Action<MatchState> Frame;
        readonly Player[] players = new Player[10];
        readonly Random random;
        double deadline, updateAt, frameAt, tickAt;
        public double Remaining(double now) => Math.Max(0, deadline - now);

        public SoloSession(string name, int skin, int outfit, string mode, Random rng = null)
        {
            random = rng ?? new Random();
            Room.mode = mode;
            for (int i = 0; i < players.Length; ++i)
            {
                var picks = new List<string>();
                if (i > 0) while (picks.Count < 7) picks.Add(Offer(picks)[0]);
                var p = players[i] = new Player {
                    name = i == 0 ? name : Cards.BotNames[i-1],
                    id = i == 0 ? "local" : "bot-" + i, bot = i > 0,
                    team = mode == "teams" ? i % 2 + 1 : 0,
                    skin = i == 0 ? skin : i % 6,
                    outfit = i == 0 ? (outfit >= 0 && outfit < 64 ? outfit : 0) : i * 23 % 64,
                    picks = picks.ToArray()
                };
                Room.players[i] = new Seat { id = p.id, name = p.name, bot = p.bot,
                    team = p.team, skin = p.skin, outfit = p.outfit, ready = picks.Count };
            }
            Room.choices = Offer(Room.picks);
        }

        string[] Offer(IList<string> picks)
        {
            int n = picks.Count;
            if (n >= 7) return Array.Empty<string>();
            int first = n < 3 ? 1 : n == 3 ? Cards.UltimateStart : Cards.ItemStart;
            int end = n < 3 ? Cards.UltimateStart : n == 3 ? Cards.ItemStart : Cards.All.Length;
            var pool = new List<string>();
            for (int i = first; i < end; i++)
                if (!picks.Contains(Cards.All[i].id)) pool.Add(Cards.All[i].id);
            var choices = new string[3];
            for (int i = 0; i < choices.Length; ++i)
            {
                int index = random.Next(pool.Count);
                choices[i] = pool[index];
                pool.RemoveAt(index);
            }
            return choices;
        }

        public void Start(double now)
        {
            deadline = now + 20;
            Publish(now);
        }

        void Publish(double now)
        {
            Room.left = Remaining(now);
            updateAt = now + (Room.phase == "draft" ? 1 : .25);
            RoomChanged?.Invoke(Room);
        }

        void Snapshot(double now)
        {
            State = Battle.Snapshot();
            Frame?.Invoke(State);
            if (State.winner != null)
            {
                Room.phase = "results";
                Publish(now);
            }
        }

        public void Pick(int step, string id, double now)
        {
            if (Room.phase != "draft" || Room.step != step || Array.IndexOf(Room.choices, id) < 0) return;
            Array.Resize(ref Room.picks, step + 1);
            Room.picks[step] = now >= deadline ? Room.choices[0] : id;
            Room.players[0].ready = ++Room.step;
            players[0].picks = Room.picks;
            Room.choices = Offer(Room.picks);
            if (Room.step < 7) deadline = now + 20;
            else
            {
                Battle = new Match(players, Room.mode, random.NextDouble);
                Room.phase = "countdown";
                deadline = now + 3;
            }
            Publish(now);
            if (Battle != null) Snapshot(now);
        }

        public void Input(MatchInput input, double? now = null)
        {
            // Browser events can arrive between two slow rendered frames. Run
            // elapsed ticks with the previous controls before applying a change.
            if (now.HasValue && Room.phase == "play") Update(now.Value);
            if (Room.phase == "play") Battle.Input("local", input);
        }

        public void Update(double now)
        {
            if (Room.phase == "results") return;
            if (Room.phase != "play")
            {
                if (now < deadline)
                {
                    if (now >= updateAt) Publish(now);
                    return;
                }
                if (Room.phase == "draft") { Pick(Room.step, Room.choices[0], now); return; }
                Room.phase = "play";
                tickAt = frameAt = now;
                Publish(now);
            }
            tickAt = Math.Max(tickAt, now - .25);
            while (tickAt + Match.Tick <= now)
            {
                Battle.Step(Match.Tick);
                tickAt += Match.Tick;
            }
            if (now >= frameAt)
            {
                frameAt = Math.Max(now, frameAt + .05);
                Snapshot(now);
            }
        }
    }
}
