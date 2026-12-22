using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using SpellBrawl;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
try
{
    if (args is [] or ["--help"] or ["-h"])
    {
        Console.WriteLine("""
            Spell Brawl — offline battles
            verify
            run      [options]
            compare  --card ID [--damage 1.1] [--cooldown 0.9] [options]

            --matches 1000     Battles or paired comparisons
            --seed 1           Unsigned 32-bit seed
            --start 0          First case index, zero based
            --players 10       2 to 10, even in teams
            --mode ffa         ffa or teams
            --map arena        arena, isles or ruins
            --workers N        Parallel battles, defaults to logical CPU count
            --max-ticks 9000   Safety limit per battle at 30 Hz
            --csv PATH         Create a new CSV with one row per battle

            JSON summary goes to stdout. Timing goes to stderr.
            """);
        return 0;
    }
    if (args is ["verify"])
    {
        Verification.Run();
        return 0;
    }
    var config = Options.Parse(args);
    using var csv = config.Csv == null ? null : new StreamWriter(File.Open(config.Csv, FileMode.CreateNew, FileAccess.Write));
    var clock = Stopwatch.StartNew();
    long before = GC.GetTotalAllocatedBytes();
    var report = Experiment.Run(config, csv);
    csv?.Flush();
    clock.Stop();
    long bytes = GC.GetTotalAllocatedBytes() - before;
    Console.Error.WriteLine($"{report.Battles} battles in {clock.Elapsed.TotalSeconds:F2}s, " +
        $"{report.Battles / clock.Elapsed.TotalSeconds:F1} battles/s, {report.Ticks / clock.Elapsed.TotalSeconds:F0} ticks/s, " +
        $"{bytes / report.Battles} bytes allocated/battle.");
    Console.WriteLine(JsonSerializer.Serialize(report.Summary(), new JsonSerializerOptions
        { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase }));
    return report.Timeouts == 0 ? 0 : 2;
}
catch (Exception error)
{
    Console.Error.WriteLine(error.Message);
    return 1;
}

internal sealed record Options(int Matches, uint Seed, int Start, int Players, string Mode, string Map,
                               int Workers, int MaxTicks, string Csv, SpellTuning Variant)
{
    public static Options Parse(string[] args)
    {
        if (args[0] is not ("run" or "compare") || args.Length % 2 == 0)
            throw new ArgumentException("Expected run or compare followed by --key value pairs. See --help.");
        var options = new Dictionary<string, string>();
        for (int i = 1; i < args.Length; i += 2)
            if (!options.TryAdd(args[i], args[i + 1])) throw new ArgumentException($"Duplicate option {args[i]}.");
        string Get(string name, string fallback) => options.Remove(name, out string value) ? value : fallback;
        int Number(string name, int fallback, int min, int max)
        {
            if (int.TryParse(Get(name, fallback.ToString()), out int n) && n >= min && n <= max) return n;
            throw new ArgumentException($"Expected {name} between {min} and {max}.");
        }
        string mode = Get("--mode", "ffa"), map = Get("--map", Maps.Default);
        if (mode is not ("ffa" or "teams")) throw new ArgumentException("Invalid --mode.");
        if (map is not (Maps.Default or "isles" or "ruins")) throw new ArgumentException("Invalid --map.");
        int players = Number("--players", 10, 2, 10);
        if (mode == "teams" && players % 2 != 0) throw new ArgumentException("Use an even --players count for teams.");
        var tuning = args[0] == "compare" ? new SpellTuning(Get("--card", null),
            double.Parse(Get("--damage", "1"), NumberStyles.Float),
            double.Parse(Get("--cooldown", "1"), NumberStyles.Float)) : null;
        int count = Number("--matches", 1000, 1, int.MaxValue);
        var settings = new Options(count, uint.Parse(Get("--seed", "1")), Number("--start", 0, 0, int.MaxValue - count),
            players, mode, map, Number("--workers", Environment.ProcessorCount, 1, 1024),
            Number("--max-ticks", 9000, 1, 90000), Get("--csv", null), tuning);
        if (options.Count > 0) throw new ArgumentException($"Unknown option {options.Keys.First()}.");
        return settings;
    }
}
