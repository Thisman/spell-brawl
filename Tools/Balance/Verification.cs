using SpellBrawl;
using SpellBrawl.Tests;
using System.Text.Json;

internal static class Verification
{
    public static void Run()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Battles.bin");
        int count = 0, ticks = 0;
        foreach (var item in CombatReplay.Cases(path))
        {
            try { ticks += new CombatReplay().Run(path, item.offset, item.size); }
            catch (Exception ex) { throw new InvalidDataException($"{item.name}: {ex.Message}", ex); }
            count++;
        }
        Console.WriteLine($"Passed {count} combat replays ({ticks} ticks).");

        var plan = Options.Parse(["compare", "--matches", "12", "--seed", "42", "--workers", "1", "--card", "ray"]);
        using var serial = new StringWriter();
        var reference = Experiment.Run(plan, serial);
        var summary = JsonSerializer.SerializeToElement(reference.Summary());
        if (reference.Timeouts != 0 || summary.GetProperty("A").GetRawText() != summary.GetProperty("B").GetRawText())
            throw new InvalidDataException("A neutral modifier changed the outcome.");
        using var parallel = new StringWriter();
        var check = Experiment.Run(plan with { Workers = 4 }, parallel);
        if (serial.ToString() != parallel.ToString() || JsonSerializer.Serialize(check.Summary()) != summary.GetRawText())
            throw new InvalidDataException("Results depend on worker count.");
        using var subset = new StringWriter();
        Experiment.Run(plan with { Start = 5, Matches = 3 }, subset);
        if (!subset.ToString().Split('\n').Skip(1).Take(6).SequenceEqual(serial.ToString().Split('\n').Skip(11).Take(6)))
            throw new InvalidDataException("A resumed run produced different battles.");
        if (Experiment.Run(plan with { MaxTicks = 1 }).Timeouts != plan.Matches * 2)
            throw new InvalidDataException("Unfinished battles were counted as completed.");
        var tuned = Experiment.Run(plan with { Variant = new SpellTuning("ray", 0) });
        var changed = JsonSerializer.SerializeToElement(tuned.Summary());
        if (changed.GetProperty("A").GetRawText() != summary.GetProperty("A").GetRawText() ||
            changed.GetProperty("B").GetRawText() == summary.GetProperty("B").GetRawText())
            throw new InvalidDataException("Variant was not isolated from the baseline.");
        Console.WriteLine("Passed paired comparisons, parallelism, restart, timeout and tuning checks.");
    }
}
