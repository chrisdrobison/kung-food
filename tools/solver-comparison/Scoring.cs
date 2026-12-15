using KungFood.Domain.Planning;

sealed record Week(IReadOnlyList<WeekCandidate?> Picks, int Leftovers);

static class Scoring
{
    public static int Score(Instance inst, Week week)
    {
        List<PlacedMeal> placed = [.. inst.Planned];
        var total = 0;
        for (var i = 0; i < inst.Nights.Count; i++)
            if (week.Picks[i] is { } c)
            {
                total += c.NightPoints + WeekProposalScoring.ForJoining(placed, inst.Nights[i].Day, c.Profile);
                placed.Add(new PlacedMeal(inst.Nights[i].Day, c.Profile));
            }
        return total;
    }

    public static int NightSum(Week w) => w.Picks.Where(p => p is not null).Sum(p => p!.NightPoints);

    public static Week FromBeam(IReadOnlyList<SolvedNight> solved) =>
        new([.. solved.Select(s => s.Pick?.Candidate)], solved.Count(s => s.Leftovers is not null));

    public static string Valid(Instance inst, Week w)
    {
        var ids = w.Picks.Where(p => p is not null).Select(p => p!.Recipe.Id).ToList();
        if (ids.Distinct().Count() != ids.Count)
            return "recipe twice";
        for (var i = 0; i < inst.Nights.Count; i++)
        {
            if (w.Picks[i] is { } c && !inst.Nights[i].Candidates.Any(x => x.Recipe.Id == c.Recipe.Id))
                return "not a candidate";
            if (inst.Nights[i].Locked && w.Picks[i] is null)
                return "locked night dropped";
        }
        if (w.Leftovers != inst.Leftovers)
            return $"leftovers {w.Leftovers}";
        return "";
    }
}
