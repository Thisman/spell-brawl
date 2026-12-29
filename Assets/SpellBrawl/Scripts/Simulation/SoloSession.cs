using System;

namespace SpellBrawl
{
    [Serializable]
    public sealed class Seat
    {
        public string id, name;
        public int skin, outfit, ready;
        public bool bot, direct, online = true;
    }

    [Serializable]
    public sealed class SoloRoom
    {
        public string t = "room", code = "SOLO", host = "local", mode = "ffa", map = Maps.Default, phase = "draft";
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

        public SoloSession(string name, int skin, int outfit, Random rng = null)
        {
            random = rng ?? new Random();
            for (int i = 0; i < players.Length; ++i)
            {
                var p = players[i] = new Player {
                    name = i == 0 ? name : Cards.BotNames[i-1],
                    id = i == 0 ? "local" : "bot-" + i, bot = i > 0,
                    picks = i == 0 ? Array.Empty<string>() : DraftRules.BotLoadout(random)
                };
                (p.outfit, p.skin) = OutfitCode.Resolve(i == 0 ? outfit : OutfitCode.ForBot(i));
                Room.players[i] = new Seat { id = p.id, name = p.name, bot = p.bot,
                    skin = p.skin, outfit = p.outfit, ready = p.picks.Length };
            }
            Room.choices = DraftRules.Offer(Room.picks, random);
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
            if (Battle.winner != null && State?.winner == null)
            {
                deadline = now + Match.ResultsDelay;
                Battle.continueAfterWin = true;
            }
            State = Battle.Snapshot(State);
            Frame?.Invoke(State);
        }

        public void Pick(int step, string id, double now)
        {
            if (Room.phase != "draft" || Room.step != step || Array.IndexOf(Room.choices, id) < 0) return;
            Array.Resize(ref Room.picks, step + 1);
            Room.picks[step] = now >= deadline ? Room.choices[0] : id;
            Room.players[0].ready = ++Room.step;
            players[0].picks = Room.picks;
            Room.choices = DraftRules.Offer(Room.picks, random);
            if (Room.step < DraftRules.PickCount) deadline = now + 20;
            else
            {
                Battle = Match.CreateSeeded(players, (uint)random.Next());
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
            if (State.winner != null && now >= deadline)
            {
                Battle.continueAfterWin = false;
                Room.phase = "results";
                Publish(now);
                return;
            }
            tickAt = Math.Max(tickAt, now - .25);
            while (tickAt + Match.Tick <= now)
            {
                Battle.Step(Match.Tick);
                tickAt += Match.Tick;
            }
            if (now >= frameAt || (Battle.winner != null && State.winner == null))
            {
                frameAt = Math.Max(now, frameAt + .05);
                Snapshot(now);
            }
        }
    }
}
