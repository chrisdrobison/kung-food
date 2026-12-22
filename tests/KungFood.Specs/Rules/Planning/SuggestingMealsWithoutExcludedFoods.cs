using KungFood.Domain.Eaters;
using KungFood.Domain.Foods;
using KungFood.Domain.Planning;
using KungFood.Domain.Recipes;
using TUnit.Assertions.Enums;
using static KungFood.Specs.Rules.Planning.PlanningExamples;

namespace KungFood.Specs.Rules.Planning;

public class SuggestingMealsWithoutExcludedFoods
{
    private static CandidateRecipe CreateRecipe(string title) => new(Guid.NewGuid(), title);

    private static Eater CreateEater(string name, params EaterFoodExclusion[] foods) =>
        new(Guid.NewGuid(), name, null, []) { FoodExclusions = foods };

    private static EaterFoodExclusion CreateAllergy(string food) =>
        new(food, FoodExclusionKind.Allergy);

    private static EaterFoodExclusion CreateAvoidedFood(string food) =>
        new(food, FoodExclusionKind.Avoids);

    private static KeyValuePair<Guid, IReadOnlyList<LineFood>> CreateRecipeFoods(
        CandidateRecipe recipe,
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
        IReadOnlyList<CandidateRecipe> recipes,
        IReadOnlyList<KeyValuePair<Guid, IReadOnlyList<LineFood>>> foods,
        IReadOnlyList<Eater> eaters,
        IReadOnlyList<CandidateRecipe>? plannedThisWeek = null,
        IReadOnlyList<CandidateRecipe>? without = null,
        params DateOnly[] days
    ) =>
        WeekProposer.Propose(
            new WeekProposalFacts(
                recipes,
                [],
                new Dictionary<Guid, DateOnly>(),
                [.. (plannedThisWeek ?? []).Select(r => new PlannedRecipe(GetDayOfWeek(0), r.Id))],
                new HashSet<Guid>(),
                [
                    .. (days.Length == 0 ? [GetDayOfWeek(1)] : days).Select(d => new ProposalNight(
                        d,
                        eaters,
                        null
                    )),
                ],
                GetDayOfWeek(0),
                (without ?? []).Select(r => r.Id).ToHashSet(),
                new Dictionary<Guid, IReadOnlyList<LineFood>>(foods),
                Week
            )
        );

    private static string[] GetTitles(WeekProposal proposal) =>
        [
            .. proposal
                .Days.SelectMany(d => (d.Pick is null ? [] : new[] { d.Pick }).Concat(d.Alternates))
                .Select(r => r.Title),
        ];

    [Test]
    public async Task A_recipe_with_a_food_an_eater_is_allergic_to_is_never_picked_or_offered_as_an_alternate_and_is_counted()
    {
        var apple = CreateRecipe("Apple crumble");
        var bean = CreateRecipe("Bean stew");
        var cashew = CreateRecipe("Cashew chicken");

        var proposal = Propose(
            [apple, bean, cashew],
            [CreateRecipeFoods(apple, "apple"), CreateRecipeFoods(cashew, "peanut")],
            [CreateEater("Sam", CreateAllergy("peanut"))],
            days: [GetDayOfWeek(1), GetDayOfWeek(2)]
        );

        await Assert.That(GetTitles(proposal)).IsEquivalentTo(["Apple crumble", "Bean stew"]);
        await Assert.That(proposal.LeftOut).IsEqualTo(1);
    }

    [Test]
    public async Task An_avoided_food_leaves_a_recipe_out_as_well()
    {
        var apple = CreateRecipe("Apple crumble");
        var soup = CreateRecipe("Mushroom soup");

        var proposal = Propose(
            [apple, soup],
            [CreateRecipeFoods(soup, "mushroom")],
            [CreateEater("Sam", CreateAvoidedFood("mushroom"))]
        );

        await Assert.That(GetTitles(proposal)).IsEquivalentTo(["Apple crumble"]);
        await Assert.That(proposal.LeftOut).IsEqualTo(1);
    }

    [Test]
    public async Task Any_eater_counts_and_a_recipe_with_two_foods_of_theirs_is_counted_once()
    {
        var apple = CreateRecipe("Apple crumble");
        var satay = CreateRecipe("Satay");
        var pancakes = CreateRecipe("Scallion pancakes");

        var proposal = Propose(
            [apple, satay, pancakes],
            [
                CreateRecipeFoods(satay, "peanut", "mushroom"),
                CreateRecipeFoods(pancakes, "green-onion"),
            ],
            [
                CreateEater("Sam", CreateAllergy("peanut"), CreateAvoidedFood("mushroom")),
                CreateEater("Robin", CreateAvoidedFood("green-onion")),
            ]
        );

        await Assert.That(GetTitles(proposal)).IsEquivalentTo(["Apple crumble"]);
        await Assert.That(proposal.LeftOut).IsEqualTo(2);
    }

    [Test]
    public async Task Nobody_avoiding_anything_leaves_nothing_out()
    {
        var satay = CreateRecipe("Satay");

        var proposal = Propose([satay], [CreateRecipeFoods(satay, "peanut")], [CreateEater("Sam")]);

        await Assert.That(GetTitles(proposal)).IsEquivalentTo(["Satay"]);
        await Assert.That(proposal.LeftOut).IsEqualTo(0);
    }

    [Test]
    public async Task A_recipe_already_planned_that_week_or_to_leave_out_is_not_counted_as_left_out()
    {
        var planned = CreateRecipe("Satay");
        var skipped = CreateRecipe("Peanut slaw");
        var noodles = CreateRecipe("Noodles");
        var apple = CreateRecipe("Apple crumble");

        var proposal = Propose(
            [planned, skipped, noodles, apple],
            [
                CreateRecipeFoods(planned, "peanut"),
                CreateRecipeFoods(skipped, "peanut"),
                CreateRecipeFoods(noodles, "peanut"),
            ],
            [CreateEater("Sam", CreateAllergy("peanut"))],
            [planned],
            [skipped]
        );

        await Assert.That(proposal.LeftOut).IsEqualTo(1);
    }

    [Test]
    public async Task When_every_recipe_is_left_out_the_day_has_no_pick()
    {
        var satay = CreateRecipe("Satay");

        var proposal = Propose(
            [satay],
            [CreateRecipeFoods(satay, "peanut")],
            [CreateEater("Sam", CreateAllergy("peanut"))]
        );

        await Assert.That(proposal.Days.Single().Pick).IsNull();
        await Assert.That(proposal.LeftOut).IsEqualTo(1);
    }
}
