using KungFood.Domain.CookLog;
using KungFood.Domain.Eaters;
using KungFood.Domain.Foods;
using KungFood.Domain.Planning;
using KungFood.Domain.Recipes;
using TUnit.Assertions.Enums;
using static KungFood.Specs.Rules.Planning.PlanningExamples;

namespace KungFood.Specs.Rules.Planning;

public class SuggestingMealsForANight
{
    private static CandidateRecipe Recipe(string title, int? minutes = null) =>
        new(Guid.NewGuid(), title, minutes);

    private static Eater Eating(string name, params EaterFoodExclusion[] foods) =>
        new(Guid.NewGuid(), name, null, []) { FoodExclusions = foods };

    private static EaterFoodExclusion Allergy(string food) => new(food, FoodExclusionKind.Allergy);

    private static KeyValuePair<Guid, IReadOnlyList<LineFood>> Uses(
        CandidateRecipe recipe,
        string food
    ) =>
        new(
            recipe.Id,
            [
                new LineFood(
                    Guid.NewGuid(),
                    new Food(food, food, [], FoodCategory.Vegetable, FoodAisle.Produce)
                ),
            ]
        );

    private static ProposalVerdict Said(
        Eater eater,
        CandidateRecipe recipe,
        Verdict latest,
        Verdict? before = null
    ) => new(recipe.Id, eater.Id, eater.Name, latest, before);

    private static WeekProposal Propose(
        IReadOnlyList<CandidateRecipe> recipes,
        IReadOnlyList<ProposalNight> nights,
        IReadOnlyList<ProposalVerdict>? verdicts = null,
        IReadOnlyList<KeyValuePair<Guid, IReadOnlyList<LineFood>>>? foods = null
    ) =>
        WeekProposer.Propose(
            new WeekProposalFacts(
                recipes,
                verdicts ?? [],
                new Dictionary<Guid, DateOnly>(),
                [],
                new HashSet<Guid>(),
                nights,
                Day(0),
                new HashSet<Guid>(),
                new Dictionary<Guid, IReadOnlyList<LineFood>>(foods ?? []),
                Week
            )
        );

    private static string[] Titles(ProposedDay day) =>
        [
            .. (day.Pick is null ? [] : new[] { day.Pick.Title }).Concat(
                day.Alternates.Select(a => a.Title)
            ),
        ];

    [Test]
    public async Task A_food_one_person_does_not_eat_leaves_a_recipe_out_only_of_the_nights_they_eat()
    {
        var sam = Eating("Sam", Allergy("peanut"));
        var robin = Eating("Robin");
        var satay = Recipe("Satay");
        var apple = Recipe("Apple crumble");

        var proposal = Propose(
            [satay, apple],
            [
                new ProposalNight(Day(1), [sam, robin], null),
                new ProposalNight(Day(2), [robin], null),
            ],
            foods: [Uses(satay, "peanut")]
        );

        await Assert.That(Titles(proposal.Days[0])).IsEquivalentTo(["Apple crumble"]);
        await Assert.That(proposal.Days[1].Pick!.Title).IsEqualTo("Satay");
    }

    [Test]
    public async Task A_recipe_kept_from_a_night_by_a_food_can_take_a_night_that_person_does_not_eat()
    {
        var sam = Eating("Sam", Allergy("peanut"));
        var robin = Eating("Robin");
        var satay = Recipe("Satay");

        var proposal = Propose(
            [satay],
            [new ProposalNight(Day(1), [sam], null), new ProposalNight(Day(2), [robin], null)],
            foods: [Uses(satay, "peanut")]
        );

        await Assert.That(proposal.Days[0].Pick).IsNull();
        await Assert.That(proposal.Days[1].Pick!.Title).IsEqualTo("Satay");
    }

    [Test]
    public async Task Left_out_counts_recipes_kept_by_a_food_from_every_night_asked_for()
    {
        var sam = Eating("Sam", Allergy("peanut"));
        var robin = Eating("Robin");
        var everywhere = Recipe("Satay");
        var someNights = Recipe("Peanut slaw");

        var proposal = Propose(
            [everywhere, someNights],
            [new ProposalNight(Day(1), [sam], null), new ProposalNight(Day(2), [sam, robin], null)],
            foods: [Uses(everywhere, "peanut"), Uses(someNights, "peanut")]
        );

        await Assert.That(proposal.LeftOut).IsEqualTo(2);

        var oneNight = Propose(
            [everywhere, someNights],
            [new ProposalNight(Day(1), [sam], null), new ProposalNight(Day(2), [robin], null)],
            foods: [Uses(everywhere, "peanut"), Uses(someNights, "peanut")]
        );

        await Assert.That(oneNight.LeftOut).IsEqualTo(0);
    }

    [Test]
    public async Task A_recipe_over_the_nights_budget_is_never_proposed_for_it()
    {
        var sam = Eating("Sam");
        var quick = Recipe("Quick eggs", 15);
        var slow = Recipe("Slow roast", 180);
        var exact = Recipe("Exact", 30);

        var proposal = Propose(
            [quick, slow, exact],
            [new ProposalNight(Day(1), [sam], 30), new ProposalNight(Day(2), [sam], null)]
        );

        await Assert.That(Titles(proposal.Days[0])).DoesNotContain("Slow roast");
        await Assert.That(Titles(proposal.Days[1]).Length).IsGreaterThan(0);
    }

    [Test]
    public async Task On_a_budgeted_night_a_recipe_with_no_time_loses_two_points_and_says_nothing_of_time()
    {
        var sam = Eating("Sam");
        var untimed = Recipe("Aa untimed");
        var timed = Recipe("Bb timed", 20);

        var verdicts = new[] { Said(sam, untimed, Verdict.Loved), Said(sam, timed, Verdict.Liked) };
        var budgeted = Propose([untimed, timed], [new ProposalNight(Day(1), [sam], 30)], verdicts);
        var open = Propose([untimed, timed], [new ProposalNight(Day(1), [sam], null)], verdicts);

        await Assert.That(budgeted.Days[0].Pick!.Title).IsEqualTo("Bb timed");
        await Assert.That(open.Days[0].Pick!.Title).IsEqualTo("Aa untimed");
    }

    [Test]
    public async Task A_recipe_on_a_budgeted_night_says_how_soon_it_is_ready_after_the_verdicts()
    {
        var sam = Eating("Sam");
        var soup = Recipe("Soup", 25);
        var pie = Recipe("Pie", 1);

        var proposal = Propose(
            [soup, pie],
            [new ProposalNight(Day(1), [sam], 30)],
            [Said(sam, soup, Verdict.Loved), Said(sam, pie, Verdict.Liked)]
        );

        await Assert
            .That(proposal.Days[0].Pick!.Reasons)
            .IsEquivalentTo(
                ["Sam loved it", "Ready in 25 minutes", "Never cooked"],
                CollectionOrdering.Matching
            );
        await Assert
            .That(proposal.Days[0].Alternates.Single().Reasons)
            .IsEquivalentTo(
                ["Sam liked it", "Ready in 1 minute", "Never cooked"],
                CollectionOrdering.Matching
            );
    }

    [Test]
    public async Task With_no_budget_a_recipes_time_is_not_a_reason()
    {
        var sam = Eating("Sam");

        var proposal = Propose([Recipe("Soup", 25)], [new ProposalNight(Day(1), [sam], null)]);

        await Assert.That(proposal.Days[0].Pick!.Reasons).IsEquivalentTo(["Never cooked"]);
    }

    [Test]
    public async Task Verdicts_count_only_for_the_eaters_of_the_night()
    {
        var sam = Eating("Sam");
        var robin = Eating("Robin");
        var lovedBySam = Recipe("Aa loved by Sam");
        var lovedByRobin = Recipe("Bb loved by Robin");
        var verdicts = new[]
        {
            Said(sam, lovedBySam, Verdict.Loved),
            Said(robin, lovedByRobin, Verdict.Loved),
        };

        var forRobin = Propose(
            [lovedBySam, lovedByRobin],
            [new ProposalNight(Day(1), [robin], null)],
            verdicts
        );
        var forSam = Propose(
            [lovedBySam, lovedByRobin],
            [new ProposalNight(Day(1), [sam], null)],
            verdicts
        );

        await Assert.That(forRobin.Days[0].Pick!.Title).IsEqualTo("Bb loved by Robin");
        await Assert
            .That(forRobin.Days[0].Pick!.Reasons)
            .IsEquivalentTo(["Robin loved it", "Never cooked"], CollectionOrdering.Matching);
        await Assert.That(forSam.Days[0].Pick!.Title).IsEqualTo("Aa loved by Sam");
    }

    [Test]
    public async Task A_recipe_an_eater_of_the_night_refused_twice_is_not_proposed_but_once_it_still_is_at_minus_eight()
    {
        var sam = Eating("Sam");
        var twice = Recipe("Aa twice");
        var once = Recipe("Bb once");
        var fresh = Recipe("Cc fresh");

        var proposal = Propose(
            [twice, once, fresh],
            [new ProposalNight(Day(1), [sam], null)],
            [
                Said(sam, twice, Verdict.Refused, Verdict.Refused),
                Said(sam, once, Verdict.Refused, Verdict.Liked),
            ]
        );

        await Assert
            .That(Titles(proposal.Days[0]))
            .IsEquivalentTo(["Cc fresh", "Bb once"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_night_has_its_own_eaters_and_budget_in_the_answer()
    {
        var sam = Eating("Sam");

        var proposal = Propose([Recipe("Soup", 10)], [new ProposalNight(Day(1), [sam], 30)]);

        var day = proposal.Days.Single();
        await Assert.That(day.Eaters.Select(e => e.Name)).IsEquivalentTo(["Sam"]);
        await Assert.That(day.Eaters.Single().Id).IsEqualTo(sam.Id);
        await Assert.That(day.BudgetMinutes).IsEqualTo(30);
    }
}
