using FluentResults;
using KungFood.Application.Eaters;
using KungFood.Application.Recipes;
using KungFood.Domain.Eaters;
using KungFood.Domain.Recipes;
using KungFood.Specs.Eaters;
using KungFood.Specs.Households;
using TUnit.Assertions.Enums;

namespace KungFood.Specs.Recipes;

public class WarningOfFoodsAnEaterDoesNotEat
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
                    [new StepGroupDraft(null, [new StepDraft("Mix.")])]
                )
            )
        ).Value;

    private static async Task<Recipe> Read(SpecSystem system, SignedUpAccount who, Guid id) =>
        (await system.Send<Result<Recipe>>(new GetRecipe(who.Caller, id))).Value;

    private static Task Set(
        SpecSystem system,
        SignedUpAccount who,
        Guid eaterId,
        params EaterFoodExclusion[] foods
    ) => system.Send<Result<Eater>>(new SetEaterFoods(who.Caller, eaterId, foods));

    private static async Task<Guid> AddEater(SpecSystem system, SignedUpAccount who, string name) =>
        (await system.Send<Result<Eater>>(new AddEater(who.Caller, name, []))).Value.Id;

    private static EaterFoodExclusion Allergy(string food) => new(food, FoodExclusionKind.Allergy);

    private static EaterFoodExclusion Avoids(string food) => new(food, FoodExclusionKind.Avoids);

    [Test]
    public async Task A_recipe_with_a_line_of_a_food_an_eater_is_allergic_to_names_the_eater_the_food_and_the_line()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        await Set(system, sam, sam.AccountId, Allergy("peanut"));
        var made = await Wrote(system, sam, "Noodles", "2 cups noodles", "1/4 cup roasted peanuts");

        var read = await Read(system, sam, made.Id);

        var conflict = read.FoodConflicts!.Single();
        var peanutLine = read.IngredientGroups[0].Lines[1].Id;
        await Assert.That(conflict.EaterId).IsEqualTo(sam.AccountId);
        await Assert.That(conflict.EaterName).IsEqualTo("Sam");
        await Assert.That(conflict.FoodId).IsEqualTo("peanut");
        await Assert.That(conflict.FoodName).IsEqualTo("Peanut");
        await Assert.That(conflict.Kind).IsEqualTo(FoodExclusionKind.Allergy);
        await Assert.That(conflict.LineIds).IsEquivalentTo([peanutLine]);
        await Assert.That(read.HouseholdAvoidsFoods).IsTrue();
    }

    [Test]
    public async Task A_food_is_found_by_any_name_the_catalogue_matches_a_line_with()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        await Set(system, sam, sam.AccountId, Avoids("green-onion"));
        var made = await Wrote(system, sam, "Rice", "3 scallions, sliced", "1 cup rice");

        var read = await Read(system, sam, made.Id);

        await Assert.That(read.FoodConflicts!.Single().FoodId).IsEqualTo("green-onion");
        await Assert.That(read.FoodConflicts!.Single().Kind).IsEqualTo(FoodExclusionKind.Avoids);
    }

    [Test]
    public async Task Every_matching_line_is_named_in_recipe_order()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        await Set(system, sam, sam.AccountId, Avoids("green-onion"));
        var made = await Wrote(system, sam, "Rice", "3 scallions", "1 cup rice", "2 green onions");

        var read = await Read(system, sam, made.Id);

        var lines = read.IngredientGroups[0].Lines;
        await Assert
            .That(read.FoodConflicts!.Single().LineIds)
            .IsEquivalentTo([lines[0].Id, lines[2].Id]);
    }

    [Test]
    public async Task A_line_the_catalogue_does_not_match_gives_no_conflict_and_a_recipe_without_a_match_has_an_empty_list()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        await Set(system, sam, sam.AccountId, Allergy("peanut"));
        var made = await Wrote(
            system,
            sam,
            "Mystery",
            "1 handful of zorbleberries",
            "peanut-ish stuff"
        );

        var read = await Read(system, sam, made.Id);

        await Assert.That(read.FoodConflicts).IsNotNull();
        await Assert.That(read.FoodConflicts!).IsEmpty();
    }

    [Test]
    public async Task A_food_that_is_only_part_of_another_catalogue_food_is_not_a_match()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        await Set(system, sam, sam.AccountId, Allergy("peanut"));
        var made = await Wrote(system, sam, "Toast", "2 tbsp peanut butter");

        var read = await Read(system, sam, made.Id);

        await Assert.That(read.FoodConflicts!).IsEmpty();
    }

    [Test]
    public async Task Allergies_come_before_avoided_foods_then_foods_by_name_then_eaters_by_name()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var robin = await AddEater(system, sam, "Robin");
        var ada = await AddEater(system, sam, "ada");
        await Set(system, sam, sam.AccountId, Allergy("peanut"), Avoids("mushroom"));
        await Set(system, sam, robin, Avoids("peanut"), Avoids("mushroom"));
        await Set(system, sam, ada, Allergy("peanut"));
        var made = await Wrote(system, sam, "Stew", "1 cup mushrooms", "1/2 cup peanuts");

        var read = await Read(system, sam, made.Id);

        await Assert
            .That(read.FoodConflicts!.Select(c => (c.Kind, c.FoodId, c.EaterName)))
            .IsEquivalentTo(
                [
                    (FoodExclusionKind.Allergy, "peanut", "ada"),
                    (FoodExclusionKind.Allergy, "peanut", "Sam"),
                    (FoodExclusionKind.Avoids, "mushroom", "Robin"),
                    (FoodExclusionKind.Avoids, "mushroom", "Sam"),
                    (FoodExclusionKind.Avoids, "peanut", "Robin"),
                ],
                CollectionOrdering.Matching
            );
    }

    [Test]
    public async Task A_recipe_read_with_nobody_avoiding_anything_has_an_empty_list()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var made = await Wrote(system, sam, "Noodles", "1/4 cup peanuts");

        var read = await Read(system, sam, made.Id);

        await Assert.That(read.FoodConflicts!).IsEmpty();
        await Assert.That(read.HouseholdAvoidsFoods).IsFalse();
    }

    [Test]
    public async Task Another_household_s_list_never_shows_on_this_household_s_recipe()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");
        await Set(system, alex, alex.AccountId, Allergy("peanut"));
        var made = await Wrote(system, sam, "Noodles", "1/4 cup peanuts");

        var read = await Read(system, sam, made.Id);

        await Assert.That(read.FoodConflicts!).IsEmpty();
    }

    [Test]
    public async Task A_removed_eater_no_longer_conflicts()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var robin = await AddEater(system, sam, "Robin");
        await Set(system, sam, robin, Allergy("peanut"));
        var made = await Wrote(system, sam, "Noodles", "1/4 cup peanuts");

        await system.Send<Result>(new RemoveEater(sam.Caller, robin));
        var read = await Read(system, sam, made.Id);

        await Assert.That(read.FoodConflicts!).IsEmpty();
    }
}
