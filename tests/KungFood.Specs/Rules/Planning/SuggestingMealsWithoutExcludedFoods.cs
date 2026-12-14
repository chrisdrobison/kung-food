using KungFood.Domain.Eaters;
using KungFood.Domain.Foods;
using KungFood.Domain.Planning;
using KungFood.Domain.Recipes;
using TUnit.Assertions.Enums;
using static KungFood.Specs.Rules.Planning.PlanningExamples;

namespace KungFood.Specs.Rules.Planning;

public class SuggestingMealsWithoutExcludedFoods
{
    private static ProposalRecipe Recipe(string title) => new(Guid.NewGuid(), title);

    private static Eater Eating(string name, params EaterFoodExclusion[] foods) =>
        new(Guid.NewGuid(), name, null, []) { FoodExclusions = foods };

    private static EaterFoodExclusion Allergy(string food) => new(food, FoodExclusionKind.Allergy);

    private static EaterFoodExclusion Avoids(string food) => new(food, FoodExclusionKind.Avoids);

    private static KeyValuePair<Guid, IReadOnlyList<LineFood>> Uses(
        ProposalRecipe recipe,
        params string[] foods
    ) =>
        new(
            recipe.Id,
            [
                .. foods.Select(f => new LineFood(
                    Guid.NewGuid(),
                    new Food(f, f, [], FoodCategory.Vegetable, FoodAisle.Produce)
                )),
            ]
        );

    private static WeekProposal Propose(
        IReadOnlyList<ProposalRecipe> recipes,
        IReadOnlyList<KeyValuePair<Guid, IReadOnlyList<LineFood>>> foods,
        IReadOnlyList<Eater> eaters,
        IReadOnlyList<ProposalRecipe>? plannedThisWeek = null,
        IReadOnlyList<ProposalRecipe>? without = null,
        params DateOnly[] days
    ) =>
        WeekProposer.Propose(
            new WeekProposalFacts(
                recipes,
                [],
                new Dictionary<Guid, DateOnly>(),
                (plannedThisWeek ?? []).Select(r => r.Id).ToHashSet(),
                new HashSet<Guid>(),
                [
                    .. (days.Length == 0 ? [Day(1)] : days).Select(d => new ProposalNight(
                        d,
                        eaters,
                        null
                    )),
                ],
                Day(0),
                (without ?? []).Select(r => r.Id).ToHashSet(),
                new Dictionary<Guid, IReadOnlyList<LineFood>>(foods)
            )
        );

    private static string[] Titles(WeekProposal proposal) =>
        [
            .. proposal
                .Days.SelectMany(d => (d.Pick is null ? [] : new[] { d.Pick }).Concat(d.Alternates))
                .Select(r => r.Title),
        ];

    [Test]
    public async Task A_recipe_with_a_food_an_eater_is_allergic_to_is_never_picked_or_offered_as_an_alternate_and_is_counted()
    {
        var apple = Recipe("Apple crumble");
        var bean = Recipe("Bean stew");
        var cashew = Recipe("Cashew chicken");

        var proposal = Propose(
            [apple, bean, cashew],
            [Uses(apple, "apple"), Uses(cashew, "peanut")],
            [Eating("Sam", Allergy("peanut"))],
            days: [Day(1), Day(2)]
        );

        await Assert
            .That(Titles(proposal))
            .IsEquivalentTo(["Apple crumble", "Bean stew"], CollectionOrdering.Matching);
        await Assert.That(proposal.LeftOut).IsEqualTo(1);
    }

    [Test]
    public async Task An_avoided_food_leaves_a_recipe_out_as_well()
    {
        var apple = Recipe("Apple crumble");
        var soup = Recipe("Mushroom soup");

        var proposal = Propose(
            [apple, soup],
            [Uses(soup, "mushroom")],
            [Eating("Sam", Avoids("mushroom"))]
        );

        await Assert.That(Titles(proposal)).IsEquivalentTo(["Apple crumble"]);
        await Assert.That(proposal.LeftOut).IsEqualTo(1);
    }

    [Test]
    public async Task Any_eater_counts_and_a_recipe_with_two_foods_of_theirs_is_counted_once()
    {
        var apple = Recipe("Apple crumble");
        var satay = Recipe("Satay");
        var pancakes = Recipe("Scallion pancakes");

        var proposal = Propose(
            [apple, satay, pancakes],
            [Uses(satay, "peanut", "mushroom"), Uses(pancakes, "green-onion")],
            [
                Eating("Sam", Allergy("peanut"), Avoids("mushroom")),
                Eating("Robin", Avoids("green-onion")),
            ]
        );

        await Assert.That(Titles(proposal)).IsEquivalentTo(["Apple crumble"]);
        await Assert.That(proposal.LeftOut).IsEqualTo(2);
    }

    [Test]
    public async Task Nobody_avoiding_anything_leaves_nothing_out()
    {
        var satay = Recipe("Satay");

        var proposal = Propose([satay], [Uses(satay, "peanut")], [Eating("Sam")]);

        await Assert.That(Titles(proposal)).IsEquivalentTo(["Satay"]);
        await Assert.That(proposal.LeftOut).IsEqualTo(0);
    }

    [Test]
    public async Task A_recipe_already_planned_that_week_or_to_leave_out_is_not_counted_as_left_out()
    {
        var planned = Recipe("Satay");
        var skipped = Recipe("Peanut slaw");
        var noodles = Recipe("Noodles");
        var apple = Recipe("Apple crumble");

        var proposal = Propose(
            [planned, skipped, noodles, apple],
            [Uses(planned, "peanut"), Uses(skipped, "peanut"), Uses(noodles, "peanut")],
            [Eating("Sam", Allergy("peanut"))],
            [planned],
            [skipped]
        );

        await Assert.That(proposal.LeftOut).IsEqualTo(1);
    }

    [Test]
    public async Task When_every_recipe_is_left_out_the_day_has_no_pick()
    {
        var satay = Recipe("Satay");

        var proposal = Propose(
            [satay],
            [Uses(satay, "peanut")],
            [Eating("Sam", Allergy("peanut"))]
        );

        await Assert.That(proposal.Days.Single().Pick).IsNull();
        await Assert.That(proposal.LeftOut).IsEqualTo(1);
    }
}
