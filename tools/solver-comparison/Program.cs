using System.Diagnostics;
using System.Text;
using Google.OrTools.Sat;
using KungFood.Domain.Planning;

var quick = args.Contains("--quick");
var detOnly = args.Contains("--determinism-only");
var sizes = detOnly ? Array.Empty<int>() : args.Contains("--sizes")
    ? args[Array.IndexOf(args, "--sizes") + 1].Split(',').Select(int.Parse).ToArray()
    : quick ? new[] { 30, 100 } : new[] { 30, 100, 300, 3000 };
var checks = args.Contains("--checks");
var seedsOf = new Dictionary<string, int> { ["A"] = 50, ["B"] = 30, ["C"] = 30 };
if (quick)
    foreach (var k in seedsOf.Keys.ToList())
        seedsOf[k] = 4;
var sets = new[] { "A", "B", "C" };
var setNames = new Dictionary<string, string>
{
    ["A"] = "7 nights, nothing planned",
    ["B"] = "5 nights + 2 planned + 1 kept pick",
    ["C"] = "7 nights, 2 leftovers nights",
};

Run(Gen.Make("A", 30, 0));
var failures = new List<string>();

if (checks)
Console.WriteLine("== Brute-force check on tiny libraries (CP-SAT optimum must equal exhaustive optimum) ==");
if (checks)
foreach (var set in sets)
{
    var ok = 0;
    for (var seed = 0; seed < 25; seed++)
    {
        var inst = Gen.Make(set, 9, 5000 + seed);
        var t0 = Stopwatch.StartNew();
        var brute = Brute.Best(inst);
        Console.Error.WriteLine($"brute {set} {seed} {t0.ElapsedMilliseconds}ms");
        var all = CpSat.Solve(inst, inst.Nights);
        var cp = Scoring.Score(inst, all.Week!);
        var beam = Scoring.FromBeam(WeekSolver.Solve(inst.Monday, inst.Nights, inst.Planned, inst.Leftovers));
        var bs = Scoring.Score(inst, beam);
        if (all.Status != CpSolverStatus.Optimal || cp != brute || bs > brute || (long)all.Objective != cp)
            failures.Add($"tiny {set} seed {seed}: brute {brute}, cp {cp} ({all.Status}, obj {all.Objective}), beam {bs}");
        else
            ok++;
    }
    Console.WriteLine($"set {set}: {ok}/25 match");
}

var rows = new List<Row>();
foreach (var size in sizes)
foreach (var set in sets)
    for (var seed = 0; seed < seedsOf[set]; seed++)
    {
        var inst = Gen.Make(set, size, seed);
        var cut = Gen.Cut(inst);
        var sw = Stopwatch.StartNew();
        var beamSolved = WeekSolver.Solve(inst.Monday, inst.Nights, inst.Planned, inst.Leftovers);
        sw.Stop();
        var beam = Scoring.FromBeam(beamSolved);
        var c40 = CpSat.Solve(inst, cut);
        var call = CpSat.Solve(inst, inst.Nights);
        var hint = CpSat.Solve(inst, inst.Nights, hint: beam);
        var row = new Row(inst, beam, Scoring.Score(inst, beam), sw.Elapsed.TotalMilliseconds, c40, call, hint);
        foreach (var (name, r) in new[] { ("cp40", c40), ("cpAll", call), ("cpHint", hint) })
            if (r.Week is null && r.Status == CpSolverStatus.Unknown)
                continue;
            else if (r.Week is null)
                failures.Add($"{size}{set}#{seed} {name} no solution {r.Status}");
            else if (Scoring.Valid(inst, r.Week) is { Length: > 0 } bad)
                failures.Add($"{size}{set}#{seed} {name} invalid: {bad}");
            else if (
                (long)r.Objective > Scoring.Score(inst, r.Week)
                || (r.Status == CpSolverStatus.Optimal && (long)r.Objective != Scoring.Score(inst, r.Week))
            )
                failures.Add($"{size}{set}#{seed} {name} objective {r.Objective} vs scored {Scoring.Score(inst, r.Week)} ({r.Status})");
        if (call.Status == CpSolverStatus.Optimal && Scoring.Score(inst, call.Week!) < row.BeamScore && beam.Leftovers == inst.Leftovers)
            failures.Add($"{size}{set}#{seed} beam {row.BeamScore} beats proven optimum {Scoring.Score(inst, call.Week!)}");
        if (c40.Status == CpSolverStatus.Optimal && call.Status == CpSolverStatus.Optimal && Scoring.Score(inst, call.Week!) < Scoring.Score(inst, c40.Week!))
            failures.Add($"{size}{set}#{seed} cpAll below cp40");
        if (size == 30 && call.Status == CpSolverStatus.Optimal && c40.Status == CpSolverStatus.Optimal && Scoring.Score(inst, call.Week!) != Scoring.Score(inst, c40.Week!))
            failures.Add($"{size}{set}#{seed} cp40 differs from cpAll on a library under 40");
        rows.Add(row);
        Console.Error.WriteLine($"{size}{set}#{seed} beam {row.BeamScore} c40 {c40.Status} {c40.Millis:F0}ms call {call.Status} {call.Millis:F0}ms");
    }

Console.WriteLine();
Console.WriteLine("== Model checks ==");
Console.WriteLine(failures.Count == 0 ? "no failures" : string.Join("\n", failures));

Console.WriteLine();
Console.WriteLine("== Results ==");
foreach (var set in sets)
{
    Console.WriteLine($"\nSet {set}: {setNames[set]}");
    Console.WriteLine("size | n | beam=best | beam gap mean/max (pts, % of best) | cut gap (cp40 vs all) | beam-only gap (beam vs cp40) | beam ms med/max | cp40 ms med/max | cpAll ms med/max | cpHint ms med/max | limit hits 40/all/hint | cp40, cpAll, cpHint below beam | cpHint gap to best mean/max | beam leftovers short");
    foreach (var size in sizes)
    {
        var rs = rows.Where(r => r.Inst.Set == set && r.Inst.Size == size).ToList();
        if (rs.Count == 0)
            continue;
        var best = rs.Select(r => r.Best).ToList();
        var bg = rs.Select(r => r.Best - r.BeamScore).ToList();
        var cg = rs.Select(r => r.Best - r.Cut40Score).ToList();
        var og = rs.Select(r => r.Cut40Score - r.BeamScore).ToList();
        var hg = rs.Select(r => r.Best - r.HintScore).ToList();
        string Share(List<int> gap)
        {
            var v = gap.Zip(best).Where(t => t.Second > 0).Select(t => 100.0 * t.First / t.Second).DefaultIfEmpty(0).ToList();
            return $"{v.Average():F1}%/{v.Max():F1}%";
        }
        string Ms(IEnumerable<double> v)
        {
            var o = v.Order().ToList();
            return $"{o[o.Count / 2]:F0}/{o[^1]:F0}";
        }
        Console.WriteLine(
            $"{size} | {rs.Count} | {bg.Count(v => v == 0)} | {bg.Average():F2}/{bg.Max()} pts, {Share(bg)} | {cg.Count(v => v == 0)} same, {cg.Average():F2}/{cg.Max()} pts, {Share(cg)} | {og.Average():F2}/{og.Max()} pts | {Ms(rs.Select(r => r.BeamMs))} | {Ms(rs.Select(r => r.C40.Millis))} | {Ms(rs.Select(r => r.All.Millis))} | {Ms(rs.Select(r => r.Hint.Millis))} | {rs.Count(r => r.C40.Status != CpSolverStatus.Optimal)}/{rs.Count(r => r.All.Status != CpSolverStatus.Optimal)}/{rs.Count(r => r.Hint.Status != CpSolverStatus.Optimal)} | {rs.Count(r => r.Cut40Score < r.BeamScore)}/{rs.Count(r => r.AllScore < r.BeamScore)}/{rs.Count(r => r.HintScore < r.BeamScore)} | {hg.Average():F2}/{hg.Max()} pts, {Share(hg)} | {rs.Count(r => r.Beam.Leftovers < r.Inst.Leftovers)}"
        );
    }
}

Console.WriteLine("\nExact comparison against the best week over the 40-per-night candidates (only instances where CP-SAT proved that optimum):");
Console.WriteLine("size+set | n | cp40 proved | beam matched | mean/max gap pts | max gap share of best | cut loss: all-candidates run found better than the proven 40-optimum, n | mean/max pts better");
foreach (var set in sets)
    foreach (var size in sizes)
    {
        var rs = rows.Where(r => r.Inst.Set == set && r.Inst.Size == size).ToList();
        var ps = rs.Where(r => r.C40.Status == CpSolverStatus.Optimal).ToList();
        if (ps.Count == 0)
        {
            Console.WriteLine($"{size}{set} | {rs.Count} | 0");
            continue;
        }
        var g = ps.Select(r => r.Cut40Score - r.BeamScore).ToList();
        var cut = ps.Select(r => Math.Max(r.AllScore, r.HintScore) - r.Cut40Score).ToList();
        Console.WriteLine(
            $"{size}{set} | {rs.Count} | {ps.Count} | {g.Count(v => v == 0)} | {g.Average():F2}/{g.Max()} | {ps.Max(r => 100.0 * (r.Cut40Score - r.BeamScore) / Math.Max(1, r.Cut40Score)):F1}% | {cut.Count(v => v > 0)} | {cut.Average():F2}/{cut.Max()}"
        );
    }

Console.WriteLine("\nrows csv: size,set,seed,beam,cp40,cpAll,hint,status40,statusAll,statusHint,msBeam,ms40,msAll,msHint,bound40,boundAll,boundHint");
foreach (var r in rows)
    Console.WriteLine(
        $"csv,{r.Inst.Size},{r.Inst.Set},{r.Inst.Seed},{r.BeamScore},{r.Cut40Score},{r.AllScore},{r.HintScore},{r.C40.Status},{r.All.Status},{r.Hint.Status},{r.BeamMs:F0},{r.C40.Millis:F0},{r.All.Millis:F0},{r.Hint.Millis:F0},{r.C40.Bound},{r.All.Bound},{r.Hint.Bound}"
    );

Console.WriteLine("\nOnly instances where cpAll proved optimality (so the gap is exact):");
foreach (var set in sets)
    foreach (var size in sizes)
    {
        var ps = rows.Where(r => r.Inst.Set == set && r.Inst.Size == size && r.All.Status == CpSolverStatus.Optimal).ToList();
        if (ps.Count == 0)
        {
            Console.WriteLine($"  {size}{set}: none proven");
            continue;
        }
        var g = ps.Select(r => r.AllScore - r.BeamScore).ToList();
        Console.WriteLine($"  {size}{set}: proven {ps.Count}, beam matched {g.Count(v => v == 0)}, mean gap {g.Average():F2}, max {g.Max()}, max share {ps.Max(r => 100.0 * (r.AllScore - r.BeamScore) / Math.Max(1, r.AllScore)):F1}%");
    }

Console.WriteLine("\nRuns that stopped on the limit: mean (best bound - best found) in points");
foreach (var set in sets)
    foreach (var size in sizes)
    {
        var rs = rows.Where(r => r.Inst.Set == set && r.Inst.Size == size).ToList();
        string Open(IEnumerable<(CpResult R, int Found)> v)
        {
            var l = v.Where(t => t.R.Status != CpSolverStatus.Optimal && t.R.Week is not null).Select(t => t.R.Bound - t.Found).ToList();
            var none = v.Count(t => t.R.Week is null);
            return (l.Count == 0 ? "-" : $"{l.Average():F1} (n={l.Count})") + (none > 0 ? $", no week found {none}" : "");
        }
        Console.WriteLine($"  {size}{set}: cp40 {Open(rs.Select(r => (r.C40, r.Cut40Score)))}; cpAll {Open(rs.Select(r => (r.All, r.AllScore)))}; cpHint {Open(rs.Select(r => (r.Hint, r.HintScore)))}");
    }

Console.WriteLine("\n== Three weeks where the beam lost ==");
var losers = rows.Where(r => r.Best > r.BeamScore && r.Beam.Leftovers == r.Inst.Leftovers && r.C40.Status == CpSolverStatus.Optimal && r.Cut40Score > r.BeamScore)
    .GroupBy(r => r.Inst.Size)
    .Select(g => g.OrderByDescending(r => r.Cut40Score - r.BeamScore).First())
    .OrderByDescending(r => r.Cut40Score - r.BeamScore)
    .Take(3)
    .ToList();
if (losers.Count < 3)
    losers = [.. rows.Where(r => r.Best > r.BeamScore && r.Beam.Leftovers == r.Inst.Leftovers).OrderByDescending(r => r.Best - r.BeamScore).Take(3)];
foreach (var r in losers)
{
    var bestWeek = new[] { r.All.Week, r.C40.Week, r.Hint.Week }.Where(w => w is not null).Select(w => w!).MaxBy(w => Scoring.Score(r.Inst, w))!;
    Console.WriteLine($"\n{r.Inst.Size}{r.Inst.Set} seed {r.Inst.Seed}: beam {r.BeamScore}, best found {r.Best}, optimum over 40 per night {(r.C40.Status == CpSolverStatus.Optimal ? r.Cut40Score.ToString() : "not proven")}");
    PrintSide(r.Inst, r.Beam, bestWeek);
}

if (checks || detOnly)
{
Console.WriteLine("\n== Determinism ==");
var d = Gen.Make("A", 30, 0);
var a1 = CpSat.Solve(d, d.Nights);
var a2 = CpSat.Solve(d, d.Nights);
var a3 = CpSat.Solve(d, d.Nights, seed: 2);
string Ids(CpResult r) => string.Join(",", r.Week!.Picks.Select(p => p?.Recipe.Title ?? "-"));
Console.WriteLine($"same seed twice identical: {Ids(a1) == Ids(a2)} ({Ids(a1)})");
Console.WriteLine($"seed 1 vs seed 2: identical {Ids(a1) == Ids(a3)} score {Scoring.Score(d, a1.Week!)} vs {Scoring.Score(d, a3.Week!)} ({Ids(a3)})");
var diff = 0;
var diffTotal = 0;
var tieDiff = 0;
for (var s = 0; s < (quick ? 5 : 20); s++)
{
    var inst = Gen.Make("A", 30, 100 + s);
    var p1 = CpSat.Solve(inst, inst.Nights, seed: 1);
    var p2 = CpSat.Solve(inst, inst.Nights, seed: 2);
    diffTotal++;
    if (Ids(p1) != Ids(p2))
        diff++;
    var t1 = CpSat.Solve(inst, inst.Nights, seed: 1, tie: true);
    var t2 = CpSat.Solve(inst, inst.Nights, seed: 2, tie: true);
    if (Ids(t1) != Ids(t2))
        tieDiff++;
    if (Scoring.Score(inst, t1.Week!) != Scoring.Score(inst, p1.Week!) && t1.Status == CpSolverStatus.Optimal && p1.Status == CpSolverStatus.Optimal)
        Console.WriteLine($"  tie-break run changed the points on seed {100 + s}");
}
Console.WriteLine($"(30-recipe instances, all proven optimal: {a1.Status}/{a3.Status})");
Console.WriteLine($"across {diffTotal} instances, seed 1 vs seed 2 chose a different week: plain {diff}, with the tie term {tieDiff}");
}

static void Run(Instance inst)
{
    WeekSolver.Solve(inst.Monday, inst.Nights, inst.Planned, inst.Leftovers);
    CpSat.Solve(inst, inst.Nights);
}

static void PrintSide(Instance inst, Week beam, Week best)
{
    string Cell(WeekCandidate? c) =>
        c is null
            ? "leftovers / none"
            : $"{c.Recipe.Title} [{string.Join("+", c.Profile.Groups.Order())}] np={c.NightPoints} fresh={string.Join(",", c.Profile.Fresh.Keys.Order())}";
    foreach (var p in inst.Planned)
        Console.WriteLine($"  planned {p.Day:ddd}: [{string.Join("+", p.Profile.Groups.Order())}] fresh={string.Join(",", p.Profile.Fresh.Keys.Order())}");
    Console.WriteLine($"  {"night",-4} | {"beam",-70} | best");
    for (var i = 0; i < inst.Nights.Count; i++)
        Console.WriteLine($"  {inst.Nights[i].Day:ddd}{(inst.Nights[i].Locked ? "*" : " ")} | {Cell(beam.Picks[i]),-70} | {Cell(best.Picks[i])}");
    int T(Week w) => Scoring.Score(inst, w);
    Console.WriteLine($"  night points {Scoring.NightSum(beam)} vs {Scoring.NightSum(best)}; week points {T(beam) - Scoring.NightSum(beam)} vs {T(best) - Scoring.NightSum(best)}; total {T(beam)} vs {T(best)}");
}

sealed record Row(Instance Inst, Week Beam, int BeamScore, double BeamMs, CpResult C40, CpResult All, CpResult Hint)
{
    public int Cut40Score => C40.Week is null ? int.MinValue / 4 : Scoring.Score(Inst, C40.Week);
    public int AllScore => All.Week is null ? int.MinValue / 4 : Scoring.Score(Inst, All.Week);
    public int HintScore => Hint.Week is null ? int.MinValue / 4 : Scoring.Score(Inst, Hint.Week);
    public int Best => Math.Max(Math.Max(BeamScore, HintScore), Math.Max(Cut40Score, AllScore));
}

static class Brute
{
    public static int Best(Instance inst)
    {
        var n = inst.Nights.Count;
        var best = int.MinValue;
        var picks = new WeekCandidate?[n];
        var used = new HashSet<Guid>();

        void Go(int i, int left)
        {
            if (i == n)
            {
                if (left == inst.Leftovers && Matchable(inst, picks))
                    best = Math.Max(best, Scoring.Score(inst, new Week([.. picks], left)));
                return;
            }
            foreach (var c in inst.Nights[i].Candidates)
                if (used.Add(c.Recipe.Id))
                {
                    picks[i] = c;
                    Go(i + 1, left);
                    used.Remove(c.Recipe.Id);
                }
            if (!inst.Nights[i].Locked && left < inst.Leftovers)
            {
                picks[i] = null;
                Go(i + 1, left + 1);
            }
        }
        Go(0, 0);
        return best;
    }

    static bool Matchable(Instance inst, WeekCandidate?[] picks)
    {
        var n = picks.Length;
        var lefts = Enumerable.Range(0, n).Where(i => picks[i] is null).ToList();
        var taken = new bool[n];
        bool Go(int k)
        {
            if (k == lefts.Count)
                return true;
            for (var j = 0; j < lefts[k]; j++)
            {
                var d = inst.Nights[lefts[k]].Day.DayNumber - inst.Nights[j].Day.DayNumber;
                if (d is >= 1 and <= WeekSolver.LeftoversReach && picks[j] is not null && !taken[j])
                {
                    taken[j] = true;
                    if (Go(k + 1))
                        return true;
                    taken[j] = false;
                }
            }
            return false;
        }
        return Go(0);
    }
}
