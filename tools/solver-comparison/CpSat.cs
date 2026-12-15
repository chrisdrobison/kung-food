using System.Diagnostics;
using Google.OrTools.Sat;
using KungFood.Domain.Foods;
using KungFood.Domain.Planning;

sealed record CpResult(Week? Week, CpSolverStatus Status, double Bound, double Objective, double Millis);

static class CpSat
{
    public static bool Chords = false;
    public static string Extra = "linearization_level:2";
    static ulong Mask(MealProfile p) =>
        p.Fresh.Keys.Aggregate(0UL, (acc, k) => acc | 1UL << int.Parse(k[1..]));

    const long Big = 7L * 65536 + 1;

    public static CpResult Solve(
        Instance inst,
        IReadOnlyList<SolverNight> nights,
        int seed = 1,
        double seconds = 10,
        bool tie = false,
        Week? hint = null
    )
    {
        var sw = Stopwatch.StartNew();
        var m = new CpModel();
        var n = nights.Count;
        var obj = LinearExpr.NewBuilder();
        var x = new BoolVar[n][];
        var pick = new LinearExpr[n];
        var plannedGroups = Enum.GetValues<FoodCategory>()
            .ToDictionary(k => k, k => inst.Planned.Count(p => p.Profile.Groups.Contains(k)));

        for (var i = 0; i < n; i++)
        {
            var cs = nights[i].Candidates;
            x[i] = new BoolVar[cs.Count];
            var sum = LinearExpr.NewBuilder();
            for (var c = 0; c < cs.Count; c++)
            {
                x[i][c] = m.NewBoolVar($"x{i}_{c}");
                sum.Add(x[i][c]);
                var coef = (long)cs[c].NightPoints;
                foreach (var p in inst.Planned)
                {
                    if (
                        Math.Abs(p.Day.DayNumber - nights[i].Day.DayNumber) == 1
                        && p.Profile.Groups.Overlaps(cs[c].Profile.Groups)
                    )
                        coef += WeekProposalScoring.SameProteinOnFollowingDays;
                    coef += Math.Min(
                        cs[c].Profile.Fresh.Keys.Count(p.Profile.Fresh.ContainsKey),
                        WeekProposalScoring.SharedFreshFoodsMaxPerPair
                    );
                }
                obj.AddTerm(x[i][c], coef * (tie ? Big : 1));
                if (tie)
                    obj.AddTerm(x[i][c], (long)(((WeekTieBreak.Key(cs[c].Recipe.Id, inst.Monday) ^ (ulong)(i + 1) * 0x9E3779B97F4A7C15UL) * 0xFF51AFD7ED558CCDUL) >> 49));
            }
            pick[i] = sum;
        }

        BoolVar[]? left = null;
        if (inst.Leftovers > 0)
        {
            left = new BoolVar[n];
            for (var i = 0; i < n; i++)
            {
                left[i] = m.NewBoolVar($"L{i}");
                m.Add(pick[i] + left[i] == 1);
                if (nights[i].Locked)
                    m.Add(left[i] == 0);
            }
            m.Add(LinearExpr.Sum(left) == inst.Leftovers);
            var src = new List<BoolVar>[n];
            for (var j = 0; j < n; j++)
                src[j] = [];
            for (var i = 0; i < n; i++)
            {
                var into = new List<BoolVar>();
                for (var j = 0; j < i; j++)
                {
                    var d = nights[i].Day.DayNumber - nights[j].Day.DayNumber;
                    if (d is >= 1 and <= WeekSolver.LeftoversReach)
                    {
                        var s = m.NewBoolVar($"s{j}_{i}");
                        into.Add(s);
                        src[j].Add(s);
                    }
                }
                m.Add(LinearExpr.Sum(into) == left[i]);
            }
            for (var j = 0; j < n; j++)
                if (src[j].Count > 0)
                    m.Add(LinearExpr.Sum(src[j]) <= pick[j]);
        }
        else
            for (var i = 0; i < n; i++)
                m.Add(pick[i] == 1);

        var byRecipe = new Dictionary<Guid, List<BoolVar>>();
        for (var i = 0; i < n; i++)
            for (var c = 0; c < x[i].Length; c++)
                (byRecipe.TryGetValue(nights[i].Candidates[c].Recipe.Id, out var l)
                    ? l
                    : byRecipe[nights[i].Candidates[c].Recipe.Id] = []).Add(x[i][c]);
        foreach (var l in byRecipe.Values)
            if (l.Count > 1)
                m.AddAtMostOne(l);

        var scale = tie ? Big : 1;
        var cats = WeekProposalScoring.ProteinGroups.ToArray();
        var g = new IntVar[n][];
        for (var i = 0; i < n; i++)
        {
            g[i] = new IntVar[cats.Length];
            for (var k = 0; k < cats.Length; k++)
            {
                g[i][k] = m.NewBoolVar($"g{i}_{k}");
                var sum = LinearExpr.NewBuilder();
                for (var c = 0; c < x[i].Length; c++)
                    if (nights[i].Candidates[c].Profile.Groups.Contains(cats[k]))
                        sum.Add(x[i][c]);
                m.Add(g[i][k] == sum);
            }
        }
        for (var k = 0; k < cats.Length; k++)
        {
            var e = m.NewIntVar(0, n, $"e{k}");
            var total = LinearExpr.NewBuilder();
            for (var i = 0; i < n; i++)
                total.Add(g[i][k]);
            m.Add(e >= total + plannedGroups[cats[k]] - 2);
            obj.AddTerm(e, scale * WeekProposalScoring.ProteinGroupInThirdMeal);
        }
        for (var i = 0; i < n; i++)
            for (var j = i + 1; j < n; j++)
                if (nights[j].Day.DayNumber - nights[i].Day.DayNumber == 1)
                {
                    var q = m.NewBoolVar($"q{i}_{j}");
                    for (var k = 0; k < cats.Length; k++)
                        m.Add(g[i][k] + g[j][k] - 1 <= q);
                    obj.AddTerm(q, scale * WeekProposalScoring.SameProteinOnFollowingDays);
                }

        var z = new Dictionary<Guid, BoolVar>();
        foreach (var (rid, l) in byRecipe)
        {
            z[rid] = m.NewBoolVar($"z{rid}");
            m.Add(z[rid] == LinearExpr.Sum(l));
        }
        var recipes = nights
            .SelectMany(nt => nt.Candidates)
            .DistinctBy(c => c.Recipe.Id)
            .Select(c => (c.Recipe.Id, Mask: Mask(c.Profile), Foods: c.Profile.Fresh.Keys.ToList()))
            .ToList();
        var foods = recipes.SelectMany(r => r.Foods).Distinct().ToList();
        foreach (var f in foods)
        {
            var users = recipes.Where(r => r.Foods.Contains(f)).Select(r => (LinearExpr)z[r.Id]).ToList();
            var h = new BoolVar[n + 1];
            var count = LinearExpr.NewBuilder();
            var one = LinearExpr.NewBuilder();
            for (var k = 0; k <= n; k++)
            {
                h[k] = m.NewBoolVar($"h{f}_{k}");
                one.Add(h[k]);
                count.AddTerm(h[k], k);
                obj.AddTerm(h[k], scale * WeekProposalScoring.SharedFreshFood * k * (k - 1) / 2);
            }
            m.Add(one == 1);
            m.Add(count == LinearExpr.Sum(users));
        }
        for (var a = 0; a < recipes.Count; a++)
            for (var b2 = a + 1; b2 < recipes.Count; b2++)
            {
                var shared = System.Numerics.BitOperations.PopCount(recipes[a].Mask & recipes[b2].Mask);
                if (shared > WeekProposalScoring.SharedFreshFoodsMaxPerPair)
                {
                    var y = m.NewBoolVar($"y{a}_{b2}");
                    m.Add(z[recipes[a].Id] + z[recipes[b2].Id] - 1 <= y);
                    obj.AddTerm(y, -scale * WeekProposalScoring.SharedFreshFood * (shared - WeekProposalScoring.SharedFreshFoodsMaxPerPair));
                }
            }

        if (hint is not null)
        {
            for (var i = 0; i < n; i++)
            {
                for (var c = 0; c < x[i].Length; c++)
                    m.AddHint(x[i][c], hint.Picks[i]?.Recipe.Id == nights[i].Candidates[c].Recipe.Id ? 1 : 0);
                if (left is not null)
                    m.AddHint(left[i], hint.Picks[i] is null ? 1 : 0);
            }
        }
        m.Maximize(obj);
        var solver = new CpSolver
        {
            StringParameters = $"num_workers:1 random_seed:{seed} max_time_in_seconds:{seconds} {Extra}{(hint is null ? "" : " repair_hint:true")}",
        };
        var status = solver.Solve(m);
        sw.Stop();
        Week? week = null;
        if (status is CpSolverStatus.Optimal or CpSolverStatus.Feasible)
        {
            var picks = new WeekCandidate?[n];
            for (var i = 0; i < n; i++)
                for (var c = 0; c < x[i].Length; c++)
                    if (solver.BooleanValue(x[i][c]))
                        picks[i] = nights[i].Candidates[c];
            week = new Week(picks, picks.Count(p => p is null));
        }
        return new CpResult(week, status, solver.BestObjectiveBound, solver.ObjectiveValue, sw.Elapsed.TotalMilliseconds);
    }
}
