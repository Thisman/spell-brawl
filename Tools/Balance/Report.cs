using SpellBrawl;

internal sealed class Report(Options config)
{
    readonly Totals baseline = new(), variant = new();
    int pairs, gained, lost;

    public long Battles => config.Matches * (config.Variant == null ? 1L : 2L);
    public long Ticks => baseline.Ticks + variant.Ticks;
    public long Timeouts => baseline.Timeouts + variant.Timeouts;

    public void Add(Battle a, Battle b)
    {
        baseline.Add(a);
        if (b == null) return;
        variant.Add(b);
        if (a.Result == "timeout" || b.Result == "timeout") return;
        pairs++;
        if (b.FocusWin && !a.FocusWin) gained++;
        if (a.FocusWin && !b.FocusWin) lost++;
    }

    // The sample unit is a matched pair, not each one of the ten players.
    // Avoid reporting a spurious zero-width interval for a small sample.
    object Paired()
    {
        double delta = (gained - lost) / (double)Math.Max(1, pairs);
        double[] interval = null;
        if (gained + lost >= 30)
        {
            double variance = ((gained + lost) / (double)pairs - delta * delta) / (pairs - 1);
            double margin = 1.96 * Math.Sqrt(Math.Max(0, variance));
            interval = [Math.Max(-1, delta - margin), Math.Min(1, delta + margin)];
        }
        return new { pairs, gained, lost, focusWinRateDelta = pairs == 0 ? (double?)null : delta, approx95 = interval };
    }

    public object Summary() => new
    {
        config.Seed, config.Start, config.Matches, Mode = "ffa", config.Map, config.Players, config.MaxTicks,
        change = config.Variant is { } v ? new { v.Spell, v.Damage, v.Cooldown } : null,
        A = baseline.Summary(),
        B = config.Variant == null ? null : variant.Summary(),
        paired = config.Variant == null ? null : Paired()
    };

    sealed class Totals
    {
        public long Ticks, Timeouts;
        int completed, draws, focusWins, deaths;
        long finishedTicks, firstDeathTicks, kills;
        double lavaDamage;
        readonly CardStats[] cards = new CardStats[Cards.All.Length];

        public void Add(Battle battle)
        {
            Ticks += battle.Ticks;
            if (battle.Result == "timeout") { Timeouts++; return; }
            completed++;
            if (battle.FocusWin) focusWins++;
            if (battle.Result == "draw") draws++;
            finishedTicks += battle.Ticks;
            if (battle.FirstDeathTick > 0) { firstDeathTicks += battle.FirstDeathTick; deaths++; }
            kills += battle.Kills;
            lavaDamage += battle.LavaDamage;
            for (int i = 0; i < cards.Length; ++i) cards[i].Add(battle.CardsPlayed[i]);
        }

        static double? Mean(double total, long n) => n == 0 ? null : total / n;
        public object Summary() => new
        {
            completed, Timeouts, draws, focusWins, focusWinRate = Mean(focusWins, completed),
            meanSeconds = Mean(finishedTicks * Match.Tick, completed),
            meanFirstDeathSeconds = Mean(firstDeathTicks * Match.Tick, deaths),
            meanKills = Mean(kills, completed), meanLavaDamage = Mean(lavaDamage, completed),
            cards = cards.Select((c, i) => new
            {
                Cards.All[i].id, c.Owners, c.Wins, ownerWinRate = Mean(c.Wins, c.Owners),
                c.Casts, c.Hits, c.Damage, c.Kills, c.Pushes
            }).Where(c => c.Owners > 0 || c.Hits > 0)
        };
    }
}
