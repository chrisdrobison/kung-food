using FluentResults;
using KungFood.Application.Eaters;
using KungFood.Application.Planning;
using KungFood.Application.Recipes;
using KungFood.Domain.Eaters;
using KungFood.Domain.Planning;
using KungFood.Domain.Recipes;
using KungFood.Specs.Eaters;
using KungFood.Specs.Households;
using static KungFood.Specs.Planning.PlanningScenes;

namespace KungFood.Specs.Planning;

public class SuggestingMealsWithoutExcludedFoods
{
    private static async Task<Recipe> Wrote(
        SpecSystem system,
        SignedUpAccount who,
        string title,
        params string[] lines
    ) =>
        (
            await system.Send<Result<Recipe>>(
                new CreateRecipe(
                    who.Caller,
                    title,
                    [
                        new IngredientGroupDraft(
                            null,
                            [
                                .. lines.Select(l => new IngredientLineDraft(
                                    l,
                                    null,
                                    null,
                                    null,
                                    null,
                                    null
                                )),
                            ]
                        ),
                    ],
                    []
                )
            )
        ).Value;

    private static Task Set(
        SpecSystem system,
        SignedUpAccount who,
        Guid eaterId,
        params EaterFoodExclusion[] foods
    ) => system.Send<Result<Eater>>(new SetEaterFoods(who.Caller, eaterId, foods));

    private static async Task<WeekProposal> Proposed(
        SpecSystem system,
        SignedUpAccount who,
        IReadOnlyList<Guid>? without = null,
        params DateOnly[] days
    ) =>
        (
            await system.Send<Result<WeekProposal>>(
                new ProposeWeek(
                    who.Caller,
                    Week,
                    days.Length == 0 ? [Day(1)] : days,
                    Day(0),
                    without ?? []
                )
            )
        ).Value;

    private static string[] Titles(WeekProposal proposal) =>
        [
            .. proposal
                .Days.SelectMany(d => (d.Pick is null ? [] : new[] { d.Pick }).Concat(d.Alternates))
                .Select(r => r.Title),
        ];

    private static EaterFoodExclusion Allergy(string food) => new(food, FoodExclusionKind.Allergy);

    private static EaterFoodExclusion Avoids(string food) => new(food, FoodExclusionKind.Avoids);

    [Test]
    public async Task A_recipe_with_a_food_a_member_is_allergic_to_is_never_picked_or_offered_as_an_alternate_and_is_counted()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        await Wrote(system, sam, "Apple crumble", "2 apples");
        await Wrote(system, sam, "Bean stew", "1 can beans");
        await Wrote(system, sam, "Cashew chicken", "1/2 cup peanuts");
        await Set(system, sam, sam.AccountId, Allergy("peanut"));

        var proposal = await Proposed(system, sam, null, Day(1), Day(2));

        await Assert.That(Titles(proposal)).IsEquivalentTo(["Apple crumble", "Bean stew"]);
        await Assert.That(proposal.LeftOut).IsEqualTo(1);
    }

    [Test]
    public async Task An_avoided_food_leaves_a_recipe_out_as_well()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        await Wrote(system, sam, "Apple crumble", "2 apples");
        await Wrote(system, sam, "Mushroom soup", "1 lb mushrooms");
        await Set(system, sam, sam.AccountId, Avoids("mushroom"));

        var proposal = await Proposed(system, sam);

        await Assert.That(Titles(proposal)).IsEquivalentTo(["Apple crumble"]);
        await Assert.That(proposal.LeftOut).IsEqualTo(1);
    }

    [Test]
    public async Task Any_eater_counts_including_one_with_no_login_and_a_recipe_is_counted_once()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var robin = (await system.Send<Result<Eater>>(new AddEater(sam.Caller, "Robin", []))).Value;
        await Wrote(system, sam, "Apple crumble", "2 apples");
        await Wrote(system, sam, "Satay", "1/2 cup peanuts", "1 lb mushrooms");
        await Wrote(system, sam, "Scallion pancakes", "4 scallions");
        await Set(system, sam, sam.AccountId, Allergy("peanut"), Avoids("mushroom"));
        await Set(system, sam, robin.Id, Avoids("green-onion"));

        var proposal = await Proposed(system, sam);

        await Assert.That(Titles(proposal)).IsEquivalentTo(["Apple crumble"]);
        await Assert.That(proposal.LeftOut).IsEqualTo(2);
    }

    [Test]
    public async Task Nobody_avoiding_anything_leaves_nothing_out()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        await Wrote(system, sam, "Satay", "1/2 cup peanuts");

        var proposal = await Proposed(system, sam);

        await Assert.That(Titles(proposal)).IsEquivalentTo(["Satay"]);
        await Assert.That(proposal.LeftOut).IsEqualTo(0);
    }

    [Test]
    public async Task A_recipe_already_planned_that_week_or_in_the_without_list_is_not_counted_as_left_out()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var planned = await Wrote(system, sam, "Satay", "1/2 cup peanuts");
        var skipped = await Wrote(system, sam, "Peanut slaw", "1/2 cup peanuts");
        await Wrote(system, sam, "Noodles", "1/2 cup peanuts");
        await Wrote(system, sam, "Apple crumble", "2 apples");
        await Set(system, sam, sam.AccountId, Allergy("peanut"));
        await PlanRecipe(system, sam, planned, Day(3));

        var proposal = await Proposed(system, sam, [skipped.Id]);

        await Assert.That(proposal.LeftOut).IsEqualTo(1);
    }

    [Test]
    public async Task A_removed_eater_no_longer_leaves_recipes_out()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var robin = (await system.Send<Result<Eater>>(new AddEater(sam.Caller, "Robin", []))).Value;
        await Wrote(system, sam, "Satay", "1/2 cup peanuts");
        await Set(system, sam, robin.Id, Allergy("peanut"));
        await system.Send<Result>(new RemoveEater(sam.Caller, robin.Id));

        var proposal = await Proposed(system, sam);

        await Assert.That(Titles(proposal)).IsEquivalentTo(["Satay"]);
        await Assert.That(proposal.LeftOut).IsEqualTo(0);
    }

    [Test]
    public async Task Another_household_s_lists_never_leave_this_household_s_recipes_out()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");
        await Wrote(system, sam, "Satay", "1/2 cup peanuts");
        await Set(system, alex, alex.AccountId, Allergy("peanut"));

        var proposal = await Proposed(system, sam);

        await Assert.That(Titles(proposal)).IsEquivalentTo(["Satay"]);
        await Assert.That(proposal.LeftOut).IsEqualTo(0);
    }

    [Test]
    public async Task When_every_recipe_is_left_out_the_day_has_no_pick()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        await Wrote(system, sam, "Satay", "1/2 cup peanuts");
        await Set(system, sam, sam.AccountId, Allergy("peanut"));

        var proposal = await Proposed(system, sam);

        await Assert.That(proposal.Days.Single().Pick).IsNull();
        await Assert.That(proposal.LeftOut).IsEqualTo(1);
    }
}
