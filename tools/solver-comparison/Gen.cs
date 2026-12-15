using KungFood.Domain.Foods;
using KungFood.Domain.Planning;

sealed class Lcg(ulong seed)
{
    private ulong _s = seed * 2862933555777941757UL + 3037000493UL;

    public int Next(int n)
    {
        _s = _s * 6364136223846793005UL + 1442695040888963407UL;
        return (int)((_s >> 33) % (ulong)n);
    }
}

sealed record Instance(
    string Set,
    int Size,
    int Seed,
    DateOnly Monday,
    IReadOnlyList<SolverNight> Nights,
    IReadOnlyList<PlacedMeal> Planned,
    int Leftovers
);

static class Gen
{
    public const int Pool = 60;
    static readonly FoodCategory[] Cats =
        [FoodCategory.Meat, FoodCategory.Poultry, FoodCategory.Seafood, FoodCategory.Legume, FoodCategory.Egg];
    static readonly int[] CatWeights = [35, 30, 10, 15, 10];

    static int Pick(Lcg r, int[] weights)
    {
        var u = r.Next(weights.Sum());
        for (var i = 0; ; i++)
            if ((u -= weights[i]) < 0)
                return i;
    }

    static int NightPoints(Lcg r)
    {
        if (r.Next(100) < 55)
            return WeekProposalScoring.NeverCooked;
        var p = new[] { 3, 2, 0, -8 }[Pick(r, [25, 40, 30, 5])];
        p += new[] { -6, 0, 2, 4 }[Pick(r, [15, 20, 30, 35])];
        if (r.Next(100) < 10)
            p += WeekProposalScoring.PlannedLastWeek;
        return p;
    }

    static MealProfile Profile(Lcg r)
    {
        var groups = new HashSet<FoodCategory>();
        var ng = new[] { 0, 1, 2 }[Pick(r, [40, 48, 12])];
        while (groups.Count < ng)
            groups.Add(Cats[Pick(r, CatWeights)]);
        var fresh = new Dictionary<string, string>();
        var nf = 2 + r.Next(5);
        while (fresh.Count < nf)
        {
            var f = r.Next(Pool) * r.Next(Pool) / Pool;
            fresh["F" + f] = "F" + f;
        }
        return new MealProfile(groups, fresh);
    }

    static Guid Id(int seed, int i)
    {
        var b = new byte[16];
        BitConverter.GetBytes(seed).CopyTo(b, 0);
        BitConverter.GetBytes(i).CopyTo(b, 4);
        return new Guid(b);
    }

    public static string Label(WeekCandidate c) => c.Recipe.Title;

    public static Instance Make(string set, int size, int seed)
    {
        var r = new Lcg((ulong)(seed * 1000 + size) + (ulong)set[0] * 7919);
        var monday = new DateOnly(2027, 1, 4).AddDays(7 * r.Next(40));
        var lib = Enumerable
            .Range(0, size)
            .Select(i =>
            {
                var np = NightPoints(r);
                var prof = Profile(r);
                return new WeekCandidate(new ProposalRecipe(Id(seed, i), $"R{i}"), np, prof);
            })
            .ToList();
        var days = Enumerable.Range(0, 7).ToList();
        List<PlacedMeal> planned = [];
        WeekCandidate? locked = null;
        var lockedDay = -1;
        var leftovers = 0;
        if (set == "B")
        {
            for (var k = 0; k < 2; k++)
            {
                var d = days[r.Next(days.Count)];
                days.Remove(d);
                planned.Add(new PlacedMeal(monday.AddDays(d), Profile(r)));
            }
            lockedDay = days[r.Next(days.Count)];
            locked = lib[r.Next(size)];
        }
        if (set == "C")
            leftovers = 2;
        var nights = days
            .Select(d =>
            {
                var day = monday.AddDays(d);
                if (d == lockedDay)
                    return new SolverNight(day, [locked!], true);
                var cands = lib.Where(c =>
                        (locked is null || c.Recipe.Id != locked.Recipe.Id) && r.Next(100) >= 5
                    )
                    .ToList();
                return new SolverNight(day, cands, false);
            })
            .ToList();
        return new Instance(set, size, seed, monday, nights, planned, leftovers);
    }

    public static IReadOnlyList<SolverNight> Cut(Instance inst) =>
        inst.Nights.Select(n =>
                n.Locked
                    ? n
                    : n with
                    {
                        Candidates = n
                            .Candidates.OrderByDescending(c => c.NightPoints)
                            .ThenBy(c => WeekTieBreak.Key(c.Recipe.Id, inst.Monday))
                            .ThenBy(c => c.Recipe.Id)
                            .Take(WeekSolver.PerNight)
                            .ToList(),
                    }
            )
            .ToList();
}
