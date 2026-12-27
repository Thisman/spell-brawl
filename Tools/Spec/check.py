"""Check the as-built Spell Brawl spec. Python 3.10+, standard library only."""
import itertools
import json
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
GAME = ROOT / "Assets/SpellBrawl"
SPEC = GAME / "Documentation~/Specification"
SIM = GAME / "Scripts/Simulation"


def read(path):
    return path.read_text(encoding="utf-8-sig")


def check(ok, reason):
    if not ok:
        raise ValueError(reason)


def rows(path):
    for line in read(path).splitlines():
        if line.startswith("|") and not line.startswith(("| ID ", "|---")):
            check(line.endswith("|"), f"{path}: incomplete table row")
            yield [s.strip() for s in line[1:-1].split("|")]


def admission(role, phase, mode, fill, n):
    if role != "host":
        return "error.hostOnly"
    if phase != "lobby":
        return "error.roundStarted"
    if not fill:
        if mode == "teams" and n != 10:
            return "error.teamsIncomplete"
        if n < 2:
            return "error.needPlayers"
    return "draft:" + str(10 if fill else n)


def verify_start():
    rules = list(rows(SPEC / "Start.md"))
    ids = set()
    for uid, *conditions, lo, hi, result in rules:
        check(len(conditions) == 4 and 1 <= int(lo) <= int(hi) <= 10, uid)
        check(uid and uid not in ids, f"Bad decision ID {uid}")
        ids.add(uid)
    reached = set()
    count = 0
    inputs = itertools.product(["host", "guest"], "lobby draft countdown play results".split(),
                               ["ffa", "teams"], [0, 1], range(1, 11))
    for role, phase, mode, fill, n in inputs:
        if role == "guest" and n == 1:
            continue
        key = (role, phase, mode, str(fill))
        applicable = [r for r in rules if int(r[5]) <= n <= int(r[6])
                      and all(x in ("*", v) for x, v in zip(r[1:5], key))]
        check(len(applicable) == 1, f"Start {key}, n={n}: matches {applicable}")
        row = applicable[0]
        reached.add(row[0])
        outcome = "draft:" + str(n) if row[-1] == "draft:n" else row[-1]
        expected = admission(role, phase, mode, fill, n)
        check(outcome == expected, f"Start {key}, n={n}: {row[0]} gives {outcome}, expected {expected}")
        count += 1
    check(reached == ids, f"Unreachable: {ids - reached}")
    return count


def catalogue():
    source = read(SIM / "Cards.cs")
    cards = [json.loads("[" + args + "]") for args in re.findall(r"new Card\((.*)\),?\s*$", source, re.M)]
    check(len(cards) == source.count("new Card(") and cards, "Card syntax changed")
    first, items = map(int, re.search(r"UltimateStart = (\d+), ItemStart = (\d+)", source).groups())
    ids = [row[1] for row in cards]
    check(len(ids) == len(set(ids)) and ids[0] == "bolt", "Duplicate IDs or wrong basic skill")
    check(first >= 6 and items-first >= 3 and len(cards)-items >= 5, "Draft pool too small")
    cases = re.findall(r'case "(\w+)":', read(SIM / "Spells.cs"))
    check(sorted(ids[:items]) == sorted(cases), "Active IDs differ from Spells.Cast")
    sim = "\n".join(read(f) for f in SIM.glob("*.cs") if f.name != "Cards.cs")
    result = ["# Карты мага", "", "[Спецификация](README.md) · [Правила](Scripts/Simulation.md) · "
              "[Исходный каталог](../../Scripts/Simulation/Cards.cs)", "",
              "Снимок карточек, формируется Tools/Spec/check.py. Числа описывают базовый вариант до модификаторов. "
              "Соответствие текста фактическим эффектам требует проверки по механикам и повторам. "
              "Идентификаторы стабильны, порядок задаёт категории драфта."]
    for i, card in enumerate(cards):
        cd, key, color, kind, ru, desc, label, en, eng, category = card
        check(all(card[1:]) and type(cd) in (float, int), key)
        check((i >= items) == (kind == "item") == (cd == 0) and
              (first <= i < items) == (kind == "ultimate"), f"Wrong group: {key}")
        check((GAME / f"Art/UI/Resources/Icons/Cards/{key}.png").is_file(), f"Missing art: {key}")
        if i >= items:
            check(f'Has("{key}")' in sim, f"No item reference: {key}")
        groups = {0: ("Базовая атака", 1), 1: ("Обычные заклинания", first-1),
                  first: ("Ульты", items-first), items: ("Предметы", len(cards)-items)}
        if i in groups:
            title, size = groups[i]
            result += ["", f"## {title} ({size})", "", "| ID | RU / EN | Тип | Откат, с | Эффект по карточке |",
                       "|---|---|---|---:|---|"]
        result.append(f"| {key} | {ru} / {en} | {label} | {cd or '—'} | {desc} |")
    return "\n".join(result) + "\n", len(cards)


def inventory():
    sources = {}
    for folder in (GAME / "Scripts", GAME / "Editor", GAME / "Plugins", ROOT / "Tools/Balance"):
        for path in sorted(folder.rglob("*")):
            if path.suffix not in (".cs", ".jslib") or {"obj", "bin"} & set(path.parts):
                continue
            check(path.stem not in sources, f"Ambiguous source: {path}")
            sources[path.stem] = path
    suites = {p.stem[:-5]: p for p in (GAME / "Tests").rglob("*Tests.cs")}
    return sources, suites


def trace():
    sources, suites = inventory()
    requirements = {}
    goals = set(re.findall(r"^\| ([A-Z]+) \|", read(SPEC / "README.md"), re.M)) - {"ID"}
    modules = {p.name for p in (GAME / "Scripts").iterdir() if p.is_dir()}
    check(modules == {p.stem for p in (SPEC / "Scripts").glob("*.md")}, "Scripts modules differ")
    used_tests = {}
    for path in [*sorted((SPEC / "Scripts").glob("*.md")), SPEC / "Editor.md"]:
        module = path.relative_to(SPEC).as_posix()
        check(f"]({module})" in read(SPEC / "README.md"), f"No navigation to {module}")
        records = list(rows(path))
        check(records, f"Empty module: {module}")
        for uid, goal, text, refs, tests in records:
            check(re.fullmatch(r"[A-Z]+-\d{2,}", uid) and uid not in requirements, f"Bad ID: {uid}")
            check(goal in goals and text and refs and tests, f"{uid}: unknown goal or empty field")
            files = refs.split()
            check(set(files) <= sources.keys(), f"{uid}: unknown source {set(files)-sources.keys()}")
            for test in tests.split():
                if test == "review":
                    check(tests == "review", uid)
                elif test == "contract":
                    check((ROOT / "Tools/Spec/Program.cs").is_file(), uid)
                elif test == "balance":
                    check("Verification" in sources, uid)
                elif test.startswith("browser:"):
                    check((GAME / "Tests/Browser~" / (test[8:]+".test.cjs")).is_file(), test)
                else:
                    suite, name = test.split(".")
                    check(suite in suites and re.search(r"\bpublic\s+(?:\w+\s+)+" + re.escape(name)
                          + r"\s*\(", read(suites[suite])), f"{uid}: missing method {test}")
                    used_tests.setdefault(suite, set()).add(uid)
            requirements[uid] = dict(goal=goal, statement=text, module=module, files=files,
                                     paths=[sources[f].relative_to(ROOT).as_posix() for f in files],
                                     checks=tests.split())
    check({r["goal"] for r in requirements.values()} == goals, "Unreferenced product goal")
    missing = set(sources) - {src for r in requirements.values() for src in r["files"]}
    check(not missing, f"No requirement for sources: {sorted(missing)}")
    check(not (suites.keys()-used_tests.keys()), f"Unmapped suites: {sorted(suites.keys()-used_tests.keys())}")
    result = ["# Обратная трассировка", "", "[Спецификация](README.md) · Формируется Tools/Spec/check.py. "
              "Связь указывает на место проверки, не гарантирует покрытие каждого условия.",
              "", "## Реализация", "", "| Файл | Требования |", "|---|---|"]
    def entry(path, links):
        name = path.relative_to(ROOT).as_posix()
        url = "../../../../" + name
        label = name.removeprefix("Assets/SpellBrawl/")
        ids = ", ".join(f"[{uid}]({requirements[uid]['module']})" for uid in sorted(links))
        result.append(f"| [{label}]({url}) | {ids} |")
    for src, path in sources.items():
        entry(path, [uid for uid, r in requirements.items() if src in r["files"]])
    result += ["", "## Наборы Unity", "", "| Набор | Требования |", "|---|---|"]
    for suite, path in sorted(suites.items()):
        entry(path, used_tests[suite])
    result += ["", "## Требуют ручной проверки", ""]
    for uid, rule in requirements.items():
        if rule["checks"] == ["review"]:
            result.append(f"- [{uid}]({rule['module']}) — {rule['statement']}")
    return "\n".join(result) + "\n", requirements, len(sources), len(suites)


def specification_version():
    settings = read(ROOT / "ProjectSettings/ProjectSettings.asset")
    versions = re.findall(r"^  bundleVersion: (.+)$", settings, re.M)
    number = r"(?:0|[1-9][0-9]*)"
    check(len(versions) == 1 and re.fullmatch(rf"{number}\.{number}\.{number}", versions[0]),
          "Expected one MAJOR.MINOR.PATCH bundleVersion")
    version = versions[0]
    page = SPEC / "README.md"
    heading, _, body = read(page).partition("\n")
    prefix = "# Spell Brawl · спецификация "
    if "--write" in sys.argv and heading != prefix + version:
        check(heading.startswith(prefix), "Missing specification version heading")
        page.write_text(prefix + version + "\n" + body, encoding="utf-8")
    check(read(page).splitlines()[0] == prefix + version,
          f"Expected specification {version}. Review changes and run --write")
    return version


def main():
    check(sys.argv[1:] in ([], ["--write"], ["--json"]), "check.py [--write | --json]")
    version = specification_version()
    decisions = verify_start()
    cards, size = catalogue()
    index, rules, files, suites = trace()
    for name, body in (("Cards.md", cards), ("Trace.md", index)):
        target = SPEC / name
        if "--write" in sys.argv:
            target.write_text(body, encoding="utf-8")
        check(target.exists() and read(target) == body, f"Stale {name}. Review changes and run --write")
    for page in SPEC.rglob("*.md"):
        for url in re.findall(r"\]\(([^)]+)\)", read(page)):
            if not url.startswith(("https://", "http://")):
                check((page.parent / url).exists(), f"{page.name}: broken link {url}")
    if "--json" in sys.argv:
        print(json.dumps(rules, indent=2))
    else:
        manual = sum(r["checks"] == ["review"] for r in rules.values())
        print(f"PASS: Spell Brawl {version}, {len(rules)} requirements ({manual} review only), {files} sources, "
              f"{suites} Unity suites, {size} cards, {decisions} start cases. No Unity execution.")


if __name__ == "__main__":
    try:
        main()
    except (ValueError, OSError) as exc:
        sys.exit(f"FAIL: {exc}")
