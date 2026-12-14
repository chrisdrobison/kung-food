using KungFood.Domain.CookLog;
using KungFood.Domain.Eaters;
using KungFood.Domain.Planning;
using KungFood.Domain.Recipes;
using TUnit.Assertions.Enums;
using static KungFood.Specs.Rules.Planning.PlanningExamples;

namespace KungFood.Specs.Rules.Planning;

public class SuggestingMeals
{
    private static readonly DateOnly Today = Day(0);

    private static ProposalRecipe Recipe(string title) => new(Guid.NewGuid(), title);

    private static readonly Dictionary<string, Eater> Known = [];

    private static Eater Named(string name)
    {
        lock (Known)
        {
            if (!Known.TryGetValue(name, out var eater))
                Known[name] = eater = new Eater(Guid.NewGuid(), name, null, []);
            return eater;
        }
    }

    private static WeekProposal Propose(
        IReadOnlyList<ProposalRecipe> recipes,
        IReadOnlyList<DateOnly> days,
        IReadOnlyList<ProposalVerdict>? verdicts = null,
        IReadOnlyDictionary<Guid, DateOnly>? lastCooked = null,
        IReadOnlyList<ProposalRecipe>? plannedThisWeek = null,
        IReadOnlyList<ProposalRecipe>? plannedLastWeek = null,
        IReadOnlyList<ProposalRecipe>? without = null,
        DateOnly? today = null
    ) =>
        WeekProposer.Propose(
            new WeekProposalFacts(
                recipes,
                verdicts ?? [],
                lastCooked ?? new Dictionary<Guid, DateOnly>(),
                (plannedThisWeek ?? []).Select(r => r.Id).ToHashSet(),
                (plannedLastWeek ?? []).Select(r => r.Id).ToHashSet(),
                [
                    .. days.Select(d => new ProposalNight(
                        d,
                        [.. (verdicts ?? []).Select(v => v.EaterName).Distinct().Select(Named)],
                        null
                    )),
                ],
                today ?? Today,
                (without ?? []).Select(r => r.Id).ToHashSet(),
                new Dictionary<Guid, IReadOnlyList<LineFood>>()
            )
        );

    private static string[] Titles(ProposedDay day) =>
        [
            .. (day.Pick is null ? [] : new[] { day.Pick.Title }).Concat(
                day.Alternates.Select(a => a.Title)
            ),
        ];

    private static ProposalVerdict Said(ProposalRecipe recipe, string eater, Verdict verdict) =>
        new(recipe.Id, Named(eater).Id, eater, verdict);

    private static IReadOnlyDictionary<Guid, DateOnly> Cooked(
        params (ProposalRecipe Recipe, DateOnly On)[] cooked
    ) => cooked.ToDictionary(c => c.Recipe.Id, c => c.On);

    [Test]
    public async Task With_nothing_known_the_days_take_recipes_by_title_ignoring_case_each_once_with_two_alternates()
    {
        var recipes = new[] { "pasta", "Apple pie", "Zucchini bake", "chili", "Dal" }
            .Select(Recipe)
            .ToList();

        var proposal = Propose(recipes, [Day(1), Day(2)]);

        await Assert.That(proposal.Days.Select(d => d.Day)).IsEquivalentTo([Day(1), Day(2)]);
        await Assert
            .That(Titles(proposal.Days[0]))
            .IsEquivalentTo(["Apple pie", "chili", "Dal"], CollectionOrdering.Matching);
        await Assert
            .That(Titles(proposal.Days[1]))
            .IsEquivalentTo(["pasta", "Zucchini bake"], CollectionOrdering.Matching);
        await Assert.That(proposal.Days[0].Pick!.Title).IsEqualTo("Apple pie");
        await Assert.That(proposal.Days[1].Alternates.Single().Title).IsEqualTo("Zucchini bake");
    }

    [Test]
    public async Task Days_are_answered_in_date_order_whatever_order_they_were_asked_in()
    {
        var proposal = Propose([Recipe("Apple"), Recipe("Bean")], [Day(3), Day(1)]);

        await Assert
            .That(proposal.Days.Select(d => d.Day))
            .IsEquivalentTo([Day(1), Day(3)], CollectionOrdering.Matching);
        await Assert.That(proposal.Days[0].Pick!.Title).IsEqualTo("Apple");
    }

    [Test]
    public async Task The_same_facts_give_the_same_answer_and_equal_titles_go_by_id()
    {
        var chilis = new[] { Recipe("Chili"), Recipe("Chili"), Recipe("Chili") };

        var first = Propose(chilis, [Day(1)]);
        var second = Propose(chilis, [Day(1)]);

        var byId = chilis.Select(c => c.Id).Order().ToArray();
        await Assert.That(first.Days[0].Pick!.RecipeId).IsEqualTo(byId[0]);
        await Assert
            .That(first.Days[0].Alternates.Select(a => a.RecipeId))
            .IsEquivalentTo(byId[1..], CollectionOrdering.Matching);
        await Assert.That(second).IsEquivalentTo(first);
    }

    [Test]
    public async Task A_recipe_loved_ranks_above_one_liked_above_one_tolerated_above_one_refused()
    {
        var refused = Recipe("Aa refused");
        var tolerated = Recipe("Bb tolerated");
        var liked = Recipe("Cc liked");
        var loved = Recipe("Dd loved");

        var proposal = Propose(
            [refused, tolerated, liked, loved],
            [Day(1)],
            [
                Said(refused, "Sam", Verdict.Refused),
                Said(tolerated, "Sam", Verdict.Tolerated),
                Said(liked, "Sam", Verdict.Liked),
                Said(loved, "Sam", Verdict.Loved),
            ],
            Cooked((refused, Day(-7)), (tolerated, Day(-7)), (liked, Day(-7)), (loved, Day(-7)))
        );

        await Assert.That(proposal.Days[0].Pick!.Title).IsEqualTo("Dd loved");
        await Assert
            .That(proposal.Days[0].Alternates.Select(a => a.Title))
            .IsEquivalentTo(["Cc liked", "Bb tolerated"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Each_eaters_verdict_adds_up()
    {
        var split = Recipe("Aa split");
        var byOne = Recipe("Bb loved by one");

        var proposal = Propose(
            [split, byOne],
            [Day(1)],
            [
                Said(split, "Sam", Verdict.Loved),
                Said(split, "Ada", Verdict.Refused),
                Said(byOne, "Sam", Verdict.Loved),
            ]
        );

        await Assert.That(proposal.Days[0].Pick!.Title).IsEqualTo("Bb loved by one");
    }

    [Test]
    public async Task Time_since_it_was_cooked_ranks_never_cooked_and_long_ago_above_recent()
    {
        var lastWeek = Recipe("Aa last week");
        var threeWeeks = Recipe("Bb three weeks");
        var never = Recipe("Cc never");
        var sixWeeks = Recipe("Dd six weeks");
        var ages = Recipe("Ee ages");

        var proposal = Propose(
            [lastWeek, threeWeeks, never, sixWeeks, ages],
            [Day(0), Day(1)],
            lastCooked: Cooked(
                (lastWeek, new DateOnly(2026, 12, 7)),
                (threeWeeks, new DateOnly(2026, 11, 25)),
                (sixWeeks, new DateOnly(2026, 11, 1)),
                (ages, new DateOnly(2026, 9, 1))
            )
        );

        await Assert
            .That(Titles(proposal.Days[0]))
            .IsEquivalentTo(["Ee ages", "Cc never", "Dd six weeks"], CollectionOrdering.Matching);
        await Assert
            .That(Titles(proposal.Days[1]))
            .IsEquivalentTo(["Bb three weeks", "Aa last week"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task The_days_since_it_was_cooked_are_counted_to_the_day_proposed()
    {
        var cooked = Recipe("Aa");
        var never = Recipe("Bb never");
        var facts = Cooked((cooked, new DateOnly(2026, 11, 20)));

        var soon = Propose([cooked, never], [Day(0)], lastCooked: facts);
        var far = Propose([cooked, never], [Day(23)], lastCooked: facts);

        await Assert.That(soon.Days[0].Pick!.Title).IsEqualTo("Bb never");
        await Assert.That(far.Days[0].Pick!.Title).IsEqualTo("Aa");
    }

    [Test]
    public async Task A_recipe_planned_the_week_before_ranks_lower_and_says_so()
    {
        var planned = Recipe("Aa");
        var other = Recipe("Bb");

        var proposal = Propose([planned, other], [Day(1)], plannedLastWeek: [planned]);

        await Assert.That(proposal.Days[0].Pick!.Title).IsEqualTo("Bb");
        await Assert
            .That(proposal.Days[0].Alternates.Single().Reasons)
            .IsEquivalentTo(["Never cooked", "Planned last week"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_recipe_already_planned_that_week_or_to_leave_out_is_never_proposed()
    {
        var planned = Recipe("Aa");
        var left = Recipe("Bb");
        var kept = Recipe("Cc");

        var proposal = Propose(
            [planned, left, kept],
            [Day(1)],
            plannedThisWeek: [planned],
            without: [left, Recipe("Not even known")]
        );

        await Assert.That(Titles(proposal.Days[0])).IsEquivalentTo(["Cc"]);
    }

    [Test]
    public async Task With_fewer_recipes_than_days_the_last_days_have_none()
    {
        var proposal = Propose(
            [Recipe("Aa"), Recipe("Bb"), Recipe("Cc")],
            [Day(1), Day(2), Day(3)]
        );

        await Assert.That(Titles(proposal.Days[0])).IsEquivalentTo(["Aa", "Bb", "Cc"]);
        await Assert.That(proposal.Days[1].Pick).IsNull();
        await Assert.That(proposal.Days[1].Alternates).IsEmpty();
        await Assert.That(proposal.Days[2].Pick).IsNull();
    }

    [Test]
    public async Task A_household_with_no_recipes_gets_no_pick()
    {
        var proposal = Propose([], [Day(1)]);

        await Assert.That(proposal.Days.Single().Pick).IsNull();
        await Assert.That(proposal.LeftOut).IsEqualTo(0);
    }

    [Test]
    public async Task Eaters_with_the_same_verdict_are_named_together_in_name_order_and_the_days_since_it_was_cooked_follow()
    {
        var stew = Recipe("Stew");

        var proposal = Propose(
            [stew],
            [Day(0)],
            [
                Said(stew, "Sam", Verdict.Loved),
                Said(stew, "Ada", Verdict.Loved),
                Said(stew, "Robin", Verdict.Refused),
            ],
            Cooked((stew, new DateOnly(2026, 12, 7)))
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
        var stew = Recipe("Stew");
        var soup = Recipe("Soup");

        var proposal = Propose(
            [stew, soup],
            [Day(0)],
            [
                Said(stew, "Sam", Verdict.Loved),
                Said(stew, "Ada", Verdict.Loved),
                Said(stew, "Robin", Verdict.Loved),
                Said(stew, "Kit", Verdict.Loved),
                Said(soup, "Ada", Verdict.Loved),
                Said(soup, "Kit", Verdict.Liked),
                Said(soup, "Robin", Verdict.Refused),
            ],
            Cooked((stew, new DateOnly(2026, 12, 7)), (soup, new DateOnly(2026, 12, 7))),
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
        var never = Recipe("Aa never");
        var weeks = Recipe("Bb weeks");
        var days = Recipe("Cc days");

        var proposal = Propose(
            [never, weeks, days],
            [Day(0)],
            lastCooked: Cooked(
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
        var today = Recipe("Aa today");
        var yesterday = Recipe("Bb yesterday");

        var proposal = Propose(
            [today, yesterday],
            [Day(0)],
            lastCooked: Cooked((today, Today), (yesterday, Today.AddDays(-1)))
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
        await Assert.That(WeekProposer.DaysFit(Week, [Day(1), Day(1)], Today)).IsFalse();
        await Assert.That(WeekProposer.DaysFit(Week, [Day(7)], Today)).IsFalse();
        await Assert.That(WeekProposer.DaysFit(Week, [Day(1), Day(2)], Day(2))).IsFalse();
    }

    [Test]
    public async Task Today_itself_and_the_last_day_of_the_week_fit()
    {
        await Assert.That(WeekProposer.DaysFit(Week, [Day(2)], Day(2))).IsTrue();
        await Assert.That(WeekProposer.DaysFit(Week, [Day(6), Day(0)], Today)).IsTrue();
    }

    [Test]
    public async Task The_days_left_to_fill_are_the_empty_days_from_today_on()
    {
        var plan = Planned(EatingOut(Day(3)));

        await Assert
            .That(WeekProposer.EmptyDays(plan, Day(2)))
            .IsEquivalentTo([Day(2), Day(4), Day(5), Day(6)], CollectionOrdering.Matching);
        await Assert.That(WeekProposer.EmptyDays(plan, Day(10))).IsEmpty();
    }
}
