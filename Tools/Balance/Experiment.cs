using SpellBrawl;

internal static class Experiment
{
    // Split work by absolute case number. Neither the thread count nor a
    // resumed run changes the draft, starting seat or combat random stream.
    public static Report Run(Options settings, TextWriter csv = null)
    {
        var report = new Report(settings);
        csv?.WriteLine("case,variant,battleSeed,focusSeat,focusTeam,focusPicks,winner,focusWin,ticks,firstDeathTick,kills,lavaDamage");
        var parallel = new ParallelOptions { MaxDegreeOfParallelism = settings.Workers };
        int end = settings.Start + settings.Matches;
        var batch = new (Battle A, Battle B)[Math.Min(256, settings.Matches)];
        for (int first = settings.Start; first < end; )
        {
            int count = Math.Min(batch.Length, end - first);
            Parallel.For(0, count, parallel, i =>
            {
                int index = first + i, seat = index % settings.Players;
                uint trial = unchecked(settings.Seed + (uint)index);
                var random = new Random(unchecked((int)trial));
                // Draw combat randomness before making any loadout decisions.
                // Include the full trial ID, since Random can alias +n and -n.
                uint seed = (uint)random.NextInt64(1L << 32) ^ trial;
                var roster = Draft(random, settings, seat);
                var a = new Battle(roster, seed, seat, settings, null);
                var b = settings.Variant == null ? null : new Battle(roster, seed, seat, settings, settings.Variant);
                batch[i] = (a, b);
            });
            // Merge in case order for stable floating point sums and CSV ordering.
            for (int i = 0; i < count; ++i)
            {
                var (a, b) = batch[i];
                report.Add(a, b);
                if (csv == null) continue;
                a.Write(csv, first + i, "A");
                b?.Write(csv, first + i, "B");
            }
            first += count;
        }
        return report;
    }

    static Player[] Draft(Random random, Options config, int focus)
    {
        var roster = new Player[config.Players];
        for (int i = 0; i < roster.Length; ++i)
        {
            var picks = DraftRules.BotLoadout(random);
            roster[i] = new Player { id = "bot-" + i, bot = true, team = config.Mode == "teams" ? i % 2 + 1 : 0,
                                     picks = picks };
        }
        // A and B have identical loadouts. Condition the rotating focus
        // player on owning the spell. Other seats keep their normal draft.
        if (config.Variant is { Spell: not "bolt" } variant && !roster[focus].Has(variant.Spell))
        {
            int slot = Cards.IndexOf(variant.Spell) >= Cards.UltimateStart ? 3 : random.Next(3);
            roster[focus].picks[slot] = variant.Spell;
        }
        return roster;
    }
}

internal struct CardStats
{
    public long Owners, Wins, Casts, Hits, Kills, Pushes;
    public double Damage;

    public void Add(CardStats other)
    {
        Owners += other.Owners;
        Wins += other.Wins;
        Casts += other.Casts;
        Hits += other.Hits;
        Kills += other.Kills;
        Pushes += other.Pushes;
        Damage += other.Damage;
    }
}

internal sealed class Battle
{
    public readonly CardStats[] CardsPlayed = new CardStats[Cards.All.Length];
    public readonly int Ticks, FirstDeathTick, Kills;
    public readonly double LavaDamage;
    public readonly bool FocusWin;
    public readonly string Result;
    readonly uint seed;
    readonly int seat;
    readonly Player focus;

    public Battle(Player[] roster, uint seed, int seat, Options settings, SpellTuning tuning)
    {
        this.seed = seed;
        this.seat = seat;
        focus = roster[seat];
        var match = Match.CreateSeeded(roster, seed, settings.Mode, settings.Map, tuning);
        match.CastAccepted += (_, spell) => CardsPlayed[Cards.IndexOf(spell)].Casts++;
        while (match.winner == null && Ticks < settings.MaxTicks)
        {
            match.Step();
            Ticks++;
            foreach (var e in match.events)
            {
                if (e.kind == "death" && FirstDeathTick == 0) FirstDeathTick = Ticks;
                if (e.kind == "hit" && e.owner == null) LavaDamage += e.applied;
                if (e.spell == null || e.kind is not ("hit" or "death")) continue;
                ref var card = ref CardsPlayed[Cards.IndexOf(e.spell)];
                if (e.kind == "death") card.Kills++;
                else
                {
                    card.Hits++;
                    if (e.push) card.Pushes++;
                    card.Damage += e.applied;
                }
            }
            // Snapshot() copies the entire world and rounds combat values.
            // Nothing in the next step depends on the drained events.
            match.events.Clear();
        }
        var winner = match.winner;
        if (winner == null) { Result = "timeout"; return; }
        Result = winner.team != 0 ? "team-" + winner.team : winner.id ?? "draw";
        foreach (var player in match.players)
        {
            bool won = winner.id == player.id || winner.team != 0 && player.team == winner.team;
            if (player.id == focus.id) FocusWin = won;
            Kills += player.kills;
            CountOwner(0, won);
            foreach (string pick in player.picks) CountOwner(Cards.IndexOf(pick), won);
        }
    }

    void CountOwner(int index, bool won)
    {
        CardsPlayed[index].Owners++;
        if (won) CardsPlayed[index].Wins++;
    }

    public void Write(TextWriter writer, int index, string variant) =>
        writer.WriteLine($"{index},{variant},{seed},{seat},{focus.team},{string.Join('|', focus.picks)},{Result}," +
                         $"{(FocusWin ? 1 : 0)},{Ticks},{FirstDeathTick},{Kills},{LavaDamage}");
}
