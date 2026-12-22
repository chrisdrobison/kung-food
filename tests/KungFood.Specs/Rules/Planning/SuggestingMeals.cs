using KungFood.Domain.CookLog;
using KungFood.Domain.Eaters;
using KungFood.Domain.Planning;
using KungFood.Domain.Recipes;
using TUnit.Assertions.Enums;
using static KungFood.Specs.Rules.Planning.PlanningExamples;

namespace KungFood.Specs.Rules.Planning;

public class SuggestingMeals
{
    private static readonly DateOnly Today = GetDayOfWeek(0);

    private static CandidateRecipe CreateRecipe(string title) => new(Guid.NewGuid(), title);

    private static readonly Dictionary<string, Eater> Known = [];

    private static Eater GetOrCreateEater(string name)
    {
        lock (Known)
        {
            if (!Known.TryGetValue(name, out var eater))
                Known[name] = eater = new Eater(Guid.NewGuid(), name, null, []);
            return eater;
        }
    }

    private static WeekProposal Propose(
        IReadOnlyList<CandidateRecipe> recipes,
        IReadOnlyList<DateOnly> days,
        IReadOnlyList<ProposalVerdict>? verdicts = null,
        IReadOnlyDictionary<Guid, DateOnly>? lastCooked = null,
        IReadOnlyList<CandidateRecipe>? plannedThisWeek = null,
        IReadOnlyList<CandidateRecipe>? plannedLastWeek = null,
        IReadOnlyList<CandidateRecipe>? without = null,
        DateOnly? today = null
    ) =>
        WeekProposer.Propose(
            new WeekProposalFacts(
                recipes,
                verdicts ?? [],
                lastCooked ?? new Dictionary<Guid, DateOnly>(),
                [.. (plannedThisWeek ?? []).Select(r => new PlannedRecipe(GetDayOfWeek(0), r.Id))],
                (plannedLastWeek ?? []).Select(r => r.Id).ToHashSet(),
                [
                    .. days.Select(d => new ProposalNight(
                        d,
                        [
                            .. (verdicts ?? [])
                                .Select(v => v.EaterName)
                                .Distinct()
                                .Select(GetOrCreateEater),
                        ],
                        null
                    )),
                ],
                today ?? Today,
                (without ?? []).Select(r => r.Id).ToHashSet(),
                new Dictionary<Guid, IReadOnlyList<LineFood>>(),
                Week
            )
        );

    private static string[] GetTitles(ProposedDay day) =>
        [
            .. (day.Pick is null ? [] : new[] { day.Pick.Title }).Concat(
                day.Alternates.Select(a => a.Title)
            ),
        ];

    private static ProposalVerdict CreateVerdict(
        CandidateRecipe recipe,
        string eater,
        Verdict verdict
    ) => new(recipe.Id, GetOrCreateEater(eater).Id, eater, verdict);

    private static IReadOnlyDictionary<Guid, DateOnly> CreateLastCookedDates(
        params (CandidateRecipe Recipe, DateOnly On)[] cooked
    ) => cooked.ToDictionary(c => c.Recipe.Id, c => c.On);

    [Test]
    public async Task With_nothing_known_each_day_gets_a_pick_used_once_and_two_alternates_that_are_no_ones_pick()
    {
        var recipes = new[]
        {
            "pasta",
            "Apple pie",
            "Zucchini bake",
            "chili",
            "Dal",
            "Soup",
            "Stew",
        }
            .Select(CreateRecipe)
            .ToList();

        var proposal = Propose(recipes, [GetDayOfWeek(1), GetDayOfWeek(2), GetDayOfWeek(3)]);

        var picks = proposal.Days.Select(d => d.Pick!.RecipeId).ToList();
        await Assert
            .That(proposal.Days.Select(d => d.Day))
            .IsEquivalentTo([GetDayOfWeek(1), GetDayOfWeek(2), GetDayOfWeek(3)]);
        await Assert.That(picks.Distinct().Count()).IsEqualTo(3);
        await Assert.That(proposal.Days.All(d => d.Alternates.Count == 2)).IsTrue();
        await Assert
            .That(proposal.Days.SelectMany(d => d.Alternates).Any(a => picks.Contains(a.RecipeId)))
            .IsFalse();
    }

    [Test]
    public async Task Days_are_answered_in_date_order_whatever_order_they_were_asked_in()
    {
        var proposal = Propose(
            [CreateRecipe("Apple"), CreateRecipe("Bean")],
            [GetDayOfWeek(3), GetDayOfWeek(1)]
        );

        await Assert
            .That(proposal.Days.Select(d => d.Day))
            .IsEquivalentTo([GetDayOfWeek(1), GetDayOfWeek(3)], CollectionOrdering.Matching);
    }

    [Test]
    public async Task The_same_facts_give_the_same_answer_whatever_the_titles()
    {
        var chilis = new[] { CreateRecipe("Chili"), CreateRecipe("Chili"), CreateRecipe("Chili") };

        var first = Propose(chilis, [GetDayOfWeek(1)]);
        var second = Propose(chilis, [GetDayOfWeek(1)]);

        await Assert.That(second).IsEquivalentTo(first);
    }

    [Test]
    public async Task A_recipe_loved_ranks_above_one_liked_above_one_tolerated_above_one_refused()
    {
        var refused = CreateRecipe("Aa refused");
        var tolerated = CreateRecipe("Bb tolerated");
        var liked = CreateRecipe("Cc liked");
        var loved = CreateRecipe("Dd loved");

        var proposal = Propose(
            [refused, tolerated, liked, loved],
            [GetDayOfWeek(1)],
            [
                CreateVerdict(refused, "Sam", Verdict.Refused),
                CreateVerdict(tolerated, "Sam", Verdict.Tolerated),
                CreateVerdict(liked, "Sam", Verdict.Liked),
                CreateVerdict(loved, "Sam", Verdict.Loved),
            ],
            CreateLastCookedDates(
                (refused, GetDayOfWeek(-7)),
                (tolerated, GetDayOfWeek(-7)),
                (liked, GetDayOfWeek(-7)),
                (loved, GetDayOfWeek(-7))
            )
        );

        await Assert.That(proposal.Days[0].Pick!.Title).IsEqualTo("Dd loved");
        await Assert
            .That(proposal.Days[0].Alternates.Select(a => a.Title))
            .IsEquivalentTo(["Cc liked", "Bb tolerated"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Each_eaters_verdict_adds_up()
    {
        var split = CreateRecipe("Aa split");
        var byOne = CreateRecipe("Bb loved by one");

        var proposal = Propose(
            [split, byOne],
            [GetDayOfWeek(1)],
            [
                CreateVerdict(split, "Sam", Verdict.Loved),
                CreateVerdict(split, "Ada", Verdict.Refused),
                CreateVerdict(byOne, "Sam", Verdict.Loved),
            ]
        );

        await Assert.That(proposal.Days[0].Pick!.Title).IsEqualTo("Bb loved by one");
    }

    [Test]
    public async Task Time_since_it_was_cooked_ranks_never_cooked_and_long_ago_above_recent()
    {
        var lastWeek = CreateRecipe("Aa last week");
        var threeWeeks = CreateRecipe("Bb three weeks");
        var never = CreateRecipe("Cc never");
        var sixWeeks = CreateRecipe("Dd six weeks");
        var ages = CreateRecipe("Ee ages");

        var proposal = Propose(
            [lastWeek, threeWeeks, never, sixWeeks, ages],
            [GetDayOfWeek(0)],
            lastCooked: CreateLastCookedDates(
                (lastWeek, new DateOnly(2026, 12, 7)),
                (threeWeeks, new DateOnly(2026, 11, 25)),
                (sixWeeks, new DateOnly(2026, 11, 1)),
                (ages, new DateOnly(2026, 9, 1))
            )
        );

        await Assert.That(proposal.Days[0].Pick!.Title).IsEqualTo("Ee ages");
        await Assert
            .That(proposal.Days[0].Alternates.Select(a => a.Title))
            .IsEquivalentTo(["Cc never", "Dd six weeks"]);
    }

    [Test]
    public async Task The_days_since_it_was_cooked_are_counted_to_the_day_proposed()
    {
        var cooked = CreateRecipe("Aa");
        var never = CreateRecipe("Bb never");
        var facts = CreateLastCookedDates((cooked, new DateOnly(2026, 11, 20)));

        var soon = Propose([cooked, never], [GetDayOfWeek(0)], lastCooked: facts);
        var far = Propose([cooked, never], [GetDayOfWeek(40)], lastCooked: facts);

        await Assert.That(soon.Days[0].Pick!.Title).IsEqualTo("Bb never");
        await Assert.That(far.Days[0].Pick!.Title).IsEqualTo("Aa");
    }

    [Test]
    public async Task A_recipe_planned_the_week_before_ranks_lower_and_says_so()
    {
        var planned = CreateRecipe("Aa");
        var other = CreateRecipe("Bb");

        var proposal = Propose([planned, other], [GetDayOfWeek(1)], plannedLastWeek: [planned]);

        await Assert.That(proposal.Days[0].Pick!.Title).IsEqualTo("Bb");
        await Assert
            .That(proposal.Days[0].Alternates.Single().Reasons)
            .IsEquivalentTo(["Never cooked", "Planned last week"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_recipe_already_planned_that_week_or_to_leave_out_is_never_proposed()
    {
        var planned = CreateRecipe("Aa");
        var left = CreateRecipe("Bb");
        var kept = CreateRecipe("Cc");

        var proposal = Propose(
            [planned, left, kept],
            [GetDayOfWeek(1)],
            plannedThisWeek: [planned],
            without: [left, CreateRecipe("Not even known")]
        );

        await Assert.That(GetTitles(proposal.Days[0])).IsEquivalentTo(["Cc"]);
    }

    [Test]
    public async Task With_fewer_recipes_than_days_the_last_days_have_none()
    {
        var proposal = Propose(
            [CreateRecipe("Aa"), CreateRecipe("Bb"), CreateRecipe("Cc")],
            [GetDayOfWeek(1), GetDayOfWeek(2), GetDayOfWeek(3), GetDayOfWeek(4), GetDayOfWeek(5)]
        );

        await Assert.That(proposal.Days.Count(d => d.Pick is not null)).IsEqualTo(3);
        await Assert.That(proposal.Days.Take(3).All(d => d.Pick is not null)).IsTrue();
        await Assert.That(proposal.Days[3].Pick).IsNull();
        await Assert.That(proposal.Days[3].Alternates).IsEmpty();
        await Assert.That(proposal.Days[4].Pick).IsNull();
    }

    [Test]
    public async Task A_household_with_no_recipes_gets_no_pick()
    {
        var proposal = Propose([], [GetDayOfWeek(1)]);

        await Assert.That(proposal.Days.Single().Pick).IsNull();
        await Assert.That(proposal.LeftOut).IsEqualTo(0);
    }

    [Test]
    public async Task Eaters_with_the_same_verdict_are_named_together_in_name_order_and_the_days_since_it_was_cooked_follow()
    {
        var stew = CreateRecipe("Stew");

        var proposal = Propose(
            [stew],
            [GetDayOfWeek(0)],
            [
                CreateVerdict(stew, "Sam", Verdict.Loved),
                CreateVerdict(stew, "Ada", Verdict.Loved),
                CreateVerdict(stew, "Robin", Verdict.Refused),
            ],
            CreateLastCookedDates((stew, new DateOnly(2026, 12, 7)))
        );

        await Assert
            .That(proposal.Days[0].Pick!.Reasons)
            .IsEquivalentTo(
                ["Ada and Sam loved it", "Robin refused it", "Cooked 7 days ago"],
                CollectionOrdering.Matching
            );
    }

    [Test]
    public async Task More_than_three_names_become_a_count_and_at_most_three_reasons_are_given()
    {
        var stew = CreateRecipe("Stew");
        var soup = CreateRecipe("Soup");

        var proposal = Propose(
            [stew, soup],
            [GetDayOfWeek(0)],
            [
                CreateVerdict(stew, "Sam", Verdict.Loved),
                CreateVerdict(stew, "Ada", Verdict.Loved),
                CreateVerdict(stew, "Robin", Verdict.Loved),
                CreateVerdict(stew, "Kit", Verdict.Loved),
                CreateVerdict(soup, "Ada", Verdict.Loved),
                CreateVerdict(soup, "Kit", Verdict.Liked),
                CreateVerdict(soup, "Robin", Verdict.Refused),
            ],
            CreateLastCookedDates(
                (stew, new DateOnly(2026, 12, 7)),
                (soup, new DateOnly(2026, 12, 7))
            ),
            plannedLastWeek: [soup]
        );

        await Assert
            .That(proposal.Days[0].Pick!.Reasons)
            .IsEquivalentTo(
                ["4 people loved it", "Cooked 7 days ago"],
                CollectionOrdering.Matching
            );
        await Assert
            .That(proposal.Days[0].Alternates.Single().Reasons)
            .IsEquivalentTo(
                ["Ada loved it", "Kit liked it", "Robin refused it"],
                CollectionOrdering.Matching
            );
    }

    [Test]
    public async Task Recency_is_said_as_never_cooked_or_weeks_or_days()
    {
        var never = CreateRecipe("Aa never");
        var weeks = CreateRecipe("Bb weeks");
        var days = CreateRecipe("Cc days");

        var proposal = Propose(
            [never, weeks, days],
            [GetDayOfWeek(0)],
            lastCooked: CreateLastCookedDates(
                (weeks, new DateOnly(2026, 11, 2)),
                (days, new DateOnly(2026, 12, 8))
            )
        );

        var reasons = proposal
            .Days[0]
            .Alternates.Prepend(proposal.Days[0].Pick!)
            .ToDictionary(r => r.Title, r => r.Reasons);
        await Assert.That(reasons["Aa never"]).IsEquivalentTo(["Never cooked"]);
        await Assert.That(reasons["Bb weeks"]).IsEquivalentTo(["Not cooked for 6 weeks"]);
        await Assert.That(reasons["Cc days"]).IsEquivalentTo(["Cooked 6 days ago"]);
    }

    [Test]
    public async Task Cooked_today_and_yesterday_are_said_so()
    {
        var today = CreateRecipe("Aa today");
        var yesterday = CreateRecipe("Bb yesterday");

        var proposal = Propose(
            [today, yesterday],
            [GetDayOfWeek(0)],
            lastCooked: CreateLastCookedDates((today, Today), (yesterday, Today.AddDays(-1)))
        );

        var reasons = proposal
            .Days[0]
            .Alternates.Prepend(proposal.Days[0].Pick!)
            .ToDictionary(r => r.Title, r => r.Reasons);
        await Assert.That(reasons["Aa today"]).IsEquivalentTo(["Cooked today"]);
        await Assert.That(reasons["Bb yesterday"]).IsEquivalentTo(["Cooked yesterday"]);
    }

    [Test]
    public async Task Days_that_are_none_repeated_outside_the_week_or_before_today_do_not_fit()
    {
        await Assert.That(WeekProposer.DaysFit(Week, [], Today)).IsFalse();
        await Assert
            .That(WeekProposer.DaysFit(Week, [GetDayOfWeek(1), GetDayOfWeek(1)], Today))
            .IsFalse();
        await Assert.That(WeekProposer.DaysFit(Week, [GetDayOfWeek(7)], Today)).IsFalse();
        await Assert
            .That(WeekProposer.DaysFit(Week, [GetDayOfWeek(1), GetDayOfWeek(2)], GetDayOfWeek(2)))
            .IsFalse();
    }

    [Test]
    public async Task Today_itself_and_the_last_day_of_the_week_fit()
    {
        await Assert.That(WeekProposer.DaysFit(Week, [GetDayOfWeek(2)], GetDayOfWeek(2))).IsTrue();
        await Assert
            .That(WeekProposer.DaysFit(Week, [GetDayOfWeek(6), GetDayOfWeek(0)], Today))
            .IsTrue();
    }

    [Test]
    public async Task The_days_left_to_fill_are_the_empty_days_from_today_on()
    {
        var plan = CreatePlan(CreateEatingOutMeal(GetDayOfWeek(3)));

        await Assert
            .That(WeekProposer.FindEmptyDays(plan, GetDayOfWeek(2)))
            .IsEquivalentTo(
                [GetDayOfWeek(2), GetDayOfWeek(4), GetDayOfWeek(5), GetDayOfWeek(6)],
                CollectionOrdering.Matching
            );
        await Assert.That(WeekProposer.FindEmptyDays(plan, GetDayOfWeek(10))).IsEmpty();
    }
}
