using SpellBrawl;

static void Require(bool ok, string detail)
{
    if (!ok) throw new InvalidDataException(detail);
}

static Match Duel(params string[] picks) => Match.CreateSeeded(
    new[] { new Player { id = "a", picks = picks }, new Player { id = "b" } }, 42);

static void Control()
{
    var matrix = new Dictionary<string, bool[]>();
    foreach (var line in File.ReadLines(Path.Combine(AppContext.BaseDirectory, "Control.md")))
    {
        if (!line.StartsWith('|') || line.StartsWith("|---") || line.StartsWith("| Ключ ")) continue;
        var cells = line.Trim('|').Split('|', StringSplitOptions.TrimEntries);
        Require(cells.Length == 6 && cells.Skip(1).All(v => v is "0" or "1"), line);
        matrix.Add(cells[0], cells.Skip(1).Select(v => v == "1").ToArray());
    }
    string[] effects = { "stun", "root", "hook", "silence", "disarm", "slow", "dance", "sheep" };
    Require(matrix.Keys.ToHashSet().SetEquals(effects), "SIM-23: unexpected status set");
    for (int mask = 0; mask < 1 << effects.Length; mask++)
    {
        var match = Duel("rush");
        var p = match.players[0];
        p.x = p.z = 0;
        p.hp = 60;
        var active = effects.Where((_, i) => (mask & (1 << i)) != 0).ToArray();
        foreach (var key in active) match.Buff(p, key, 1);
        match.Control(p, new MatchInput { x = 1, jump = true });
        match.Cast(p, 0, new MatchInput { ax = 1 });
        match.Cast(p, 1, new MatchInput { ax = 1 });
        match.Health(p, 1);
        match.Step();
        bool[] actual = { p.x > 0, p.y > 0, p.cd[0] > 0, p.cd[1] > 0, p.hp > 60 };
        for (int column = 0; column < actual.Length; column++)
        {
            bool expected = active.All(key => matrix[key][column]);
            Require(actual[column] == expected,
                $"SIM-23/24 {string.Join("+", active)} column {column+1}: expected {expected}, got {actual[column]}");
        }
    }
}

static void Draft()
{
    for (int seed = 0; seed < 100; seed++)
    {
        var rng = new Random(seed);
        var picks = new List<string>();
        for (int i = 0; i < 7; i++)
        {
            var offer = DraftRules.Offer(picks, rng);
            Require(offer.Length == 3 && offer.Distinct().Count() == 3, $"SIM-02 {seed}/{i}");
            foreach (var id in offer)
            {
                string kind = Cards.Get(id).category;
                Require(!picks.Contains(id) && id != "bolt" && (i == 3) == (kind == "ultimate")
                    && (i > 3) == (kind == "item"), $"SIM-01 {seed}/{i} {id}");
            }
            picks.Add(offer[rng.Next(3)]);
        }
        Require(DraftRules.Offer(picks, rng).Length == 0, $"SIM-02 end {seed}");
    }
}

static void Edges()
{
    foreach (var (time, radius) in new[] { (89,24), (90,24), (150,12), (210,0), (211,0) })
    {
        var match = Duel();
        match.time = time - Match.Tick;
        match.players[0].x = radius;
        match.players[0].z = 0;
        match.Step();
        Require(Math.Abs(match.radius - radius) < 1e-8 && match.players[0].outside == (radius == 0),
            $"SIM-14 t={time} radius={match.radius}");
    }
    foreach (var (damage, hp, used) in new[] { (90,30,false), (91,64,true), (120,0,false) })
    {
        var match = Duel("potion");
        var p = match.players[0];
        match.Hit(match.players[1], p, "bolt", damage);
        Require(p.hp == hp && p.usedPotion == used && p.alive == (hp > 0), $"SIM-21 damage={damage}");
    }
}

Control();
Draft();
Edges();
Console.WriteLine("PASS: 256 control combinations, 100 draft seeds, 5 ring and 3 potion cases.");
