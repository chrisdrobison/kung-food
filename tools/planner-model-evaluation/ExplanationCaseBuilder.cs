using KungFood.Domain.CookLog;
using KungFood.Domain.Eaters;
using KungFood.Domain.Planning;
using KungFood.Domain.Recipes;

namespace KungFood.PlannerModelEvaluation;

/// <summary>Builds invented weeks by running the real <see cref="WeekProposer"/> on slices of the invented library, so reasons and links are the solver's own.</summary>
public static class ExplanationCaseBuilder
{
    public const int Weeks = 24;

    private static readonly Verdict[] Verdicts =
    [
        Verdict.Loved,
        Verdict.Liked,
        Verdict.Tolerated,
        Verdict.Refused,
    ];

    public static IReadOnlyList<ExplanationCase> Build() =>
        [.. Enumerable.Range(0, Weeks).Select(Week)];

    private static ExplanationCase Week(int w)
    {
        var rnd = new Random(1000 + w);
        var monday = new DateOnly(2027, 1, 4).AddDays(7 * w);
        var dayCount = 5 + w % 3;
        var offset = (7 - dayCount) * (w % 2);
        var library = InventedLibrary.Recipes.OrderBy(_ => rnd.Next()).Take(16 + w % 12).ToList();
        var foods = InventedLibrary.Foods.ToDictionary(f => f.Name);
        Eater[] eaters =
        [
            new(new Guid(901, 0, 0, [0, 0, 0, 0, 0, 0, 0, 1]), "Ana", null, []),
            new(new Guid(902, 0, 0, [0, 0, 0, 0, 0, 0, 0, 1]), "Ben", null, []),
        ];

        var nights = Enumerable
            .Range(offset, dayCount)
            .Select(
                (d, i) =>
                    new ProposalNight(
                        monday.AddDays(d),
                        eaters,
                        w % 4 == 1 && i % 2 == 0 ? 30
                            : w % 4 == 2 && i % 3 == 0 ? 45
                            : null
                    )
            )
            .ToList();
        List<ProposalVerdict> verdicts = [];
        foreach (var r in library.Take(7))
        {
            var e = eaters[rnd.Next(2)];
            verdicts.Add(
                new ProposalVerdict(r.Id, e.Id, e.Name, Verdicts[rnd.Next(Verdicts.Length)])
            );
        }
        var facts = new WeekProposalFacts(
            [.. library.Select(r => new ProposalRecipe(r.Id, r.Title, r.TotalMinutes))],
            verdicts,
            library
                .OrderBy(_ => rnd.Next())
                .Take(5)
                .ToDictionary(r => r.Id, _ => monday.AddDays(-rnd.Next(3, 90))),
            [],
            library.OrderBy(_ => rnd.Next()).Take(2).Select(r => r.Id).ToHashSet(),
            nights,
            monday,
            new HashSet<Guid>(),
            library.ToDictionary(
                r => r.Id,
                r =>
                    (IReadOnlyList<LineFood>)
                        [.. r.Foods.Select(f => new LineFood(Guid.NewGuid(), foods[f]))]
            ),
            monday,
            null,
            w % 8 == 5 ? 1 : 0
        );

        var proposal = WeekProposer.Propose(facts);
        var picked = proposal.Days.Where(d => d.Pick is not null).ToList();
        var profiles = picked.ToDictionary(
            d => d.Day,
            d => MealProfile.Of(facts.FoodsByRecipe[d.Pick!.RecipeId])
        );
        var days = picked
            .Select(d =>
            {
                var recipe = library.First(r => r.Id == d.Pick!.RecipeId);
                var profile = profiles[d.Day];
                return new DayFacts(
                    ToPlanDay(d.Day),
                    recipe.Title,
                    recipe.TotalMinutes,
                    [.. profile.Groups.Select(g => g.ToString().ToLowerInvariant()).Order()],
                    [.. profile.Fresh.Values.Order()],
                    d.Pick!.Reasons,
                    [
                        .. picked
                            .Where(o => o.Day != d.Day)
                            .Select(o => new DayLink(
                                ToPlanDay(o.Day),
                                [
                                    .. profile
                                        .Fresh.Where(f => profiles[o.Day].Fresh.ContainsKey(f.Key))
                                        .Select(f => f.Value)
                                        .Order(),
                                ]
                            ))
                            .Where(l => l.SharedFreshFoods.Count > 0)
                            .OrderBy(l => l.Day),
                    ]
                );
            })
            .ToList();
        var limited = nights.Count(n => n.BudgetMinutes is not null);
        return new ExplanationCase(
            $"e{w + 1:000}",
            $"{dayCount} days, {limited} with a time limit, {proposal.Days.Count - picked.Count} leftovers or empty",
            days
        );
    }

    private static PlanDay ToPlanDay(DateOnly day) =>
        day.DayOfWeek switch
        {
            DayOfWeek.Sunday => PlanDay.Sunday,
            var d => (PlanDay)((int)d - 1),
        };
}
