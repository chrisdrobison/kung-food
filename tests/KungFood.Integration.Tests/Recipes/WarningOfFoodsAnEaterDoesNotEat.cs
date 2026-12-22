using FluentResults;
using KungFood.Application.Eaters;
using KungFood.Application.Recipes;
using KungFood.Domain.Eaters;
using KungFood.Domain.Households;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.Planning;
using KungFood.Integration.Tests.UseCases;
using TUnit.Assertions.Enums;

namespace KungFood.Integration.Tests.Recipes;

public class WarningOfFoodsAnEaterDoesNotEat
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private async Task<Recipe> CreateRecipeAsync(Caller who, string title, params string[] lines) =>
        (
            await App.Send<Result<Recipe>>(
                new CreateRecipe(
                    who,
                    title,
                    [
                        new IngredientGroupInput(
                            null,
                            [
                                .. lines.Select(l => new IngredientLineInput(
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
                    [new StepGroupInput(null, [new StepInput("Mix.")])]
                )
            )
        ).Value;

    private async Task<Recipe> Read(Caller who, Guid id) =>
        (await App.Send<Result<Recipe>>(new GetRecipe(who, id))).Value;

    private Task SetEaterFoodsAsync(Caller who, Guid eaterId, params EaterFoodExclusion[] foods) =>
        App.Send<Result<Eater>>(new SetEaterFoods(who, eaterId, foods));

    private async Task<Guid> AddEater(Caller who, string name) =>
        (await App.Send<Result<Eater>>(new AddEater(who, name, []))).Value.Id;

    private EaterFoodExclusion CreateAllergy(string food) => new(food, FoodExclusionKind.Allergy);

    private EaterFoodExclusion CreateAvoidedFood(string food) =>
        new(food, FoodExclusionKind.Avoids);

    [Test]
    public async Task A_recipe_with_a_line_of_a_food_an_eater_is_allergic_to_names_the_eater_the_food_and_the_line()
    {
        var sam = await App.CreateHouseholdAsync();
        var samEater = await AddEater(sam, "Sam");
        await SetEaterFoodsAsync(sam, samEater, CreateAllergy("peanut"));
        var made = await CreateRecipeAsync(
            sam,
            "Noodles",
            "2 cups noodles",
            "1/4 cup roasted peanuts"
        );

        var read = await Read(sam, made.Id);

        var conflict = read.FoodConflicts!.Single();
        var peanutLine = read.IngredientGroups[0].Lines[1].Id;
        await Assert.That(conflict.EaterId).IsEqualTo(samEater);
        await Assert.That(conflict.EaterName).IsEqualTo("Sam");
        await Assert.That(conflict.FoodId).IsEqualTo("peanut");
        await Assert.That(conflict.FoodName).IsEqualTo("Peanut");
        await Assert.That(conflict.Kind).IsEqualTo(FoodExclusionKind.Allergy);
        await Assert.That(conflict.LineIds).IsEquivalentTo([peanutLine]);
    }

    [Test]
    public async Task A_food_is_found_by_any_name_the_catalogue_matches_a_line_with()
    {
        var sam = await App.CreateHouseholdAsync();
        await SetEaterFoodsAsync(sam, await AddEater(sam, "Sam"), CreateAvoidedFood("green-onion"));
        var made = await CreateRecipeAsync(sam, "Rice", "3 scallions, sliced", "1 cup rice");

        var read = await Read(sam, made.Id);

        await Assert.That(read.FoodConflicts!.Single().FoodId).IsEqualTo("green-onion");
        await Assert.That(read.FoodConflicts!.Single().Kind).IsEqualTo(FoodExclusionKind.Avoids);
    }

    [Test]
    public async Task Every_matching_line_is_named_in_recipe_order()
    {
        var sam = await App.CreateHouseholdAsync();
        await SetEaterFoodsAsync(sam, await AddEater(sam, "Sam"), CreateAvoidedFood("green-onion"));
        var made = await CreateRecipeAsync(
            sam,
            "Rice",
            "3 scallions",
            "1 cup rice",
            "2 green onions"
        );

        var read = await Read(sam, made.Id);

        var lines = read.IngredientGroups[0].Lines;
        await Assert
            .That(read.FoodConflicts!.Single().LineIds)
            .IsEquivalentTo([lines[0].Id, lines[2].Id]);
    }

    [Test]
    public async Task A_line_the_catalogue_does_not_match_gives_no_conflict_and_a_recipe_without_a_match_has_an_empty_list()
    {
        var sam = await App.CreateHouseholdAsync();
        await SetEaterFoodsAsync(sam, await AddEater(sam, "Sam"), CreateAllergy("peanut"));
        var made = await CreateRecipeAsync(
            sam,
            "Mystery",
            "1 handful of zorbleberries",
            "peanut-ish stuff"
        );

        var read = await Read(sam, made.Id);

        await Assert.That(read.FoodConflicts).IsNotNull();
        await Assert.That(read.FoodConflicts!).IsEmpty();
    }

    [Test]
    public async Task A_food_that_is_only_part_of_another_catalogue_food_is_not_a_match()
    {
        var sam = await App.CreateHouseholdAsync();
        await SetEaterFoodsAsync(sam, await AddEater(sam, "Sam"), CreateAllergy("peanut"));
        var made = await CreateRecipeAsync(sam, "Toast", "2 tbsp peanut butter");

        var read = await Read(sam, made.Id);

        await Assert.That(read.FoodConflicts!).IsEmpty();
    }

    [Test]
    public async Task Allergies_come_before_avoided_foods_then_foods_by_name_then_eaters_by_name()
    {
        var sam = await App.CreateHouseholdAsync();
        var robin = await AddEater(sam, "Robin");
        var ada = await AddEater(sam, "ada");
        await SetEaterFoodsAsync(
            sam,
            await AddEater(sam, "Sam"),
            CreateAllergy("peanut"),
            CreateAvoidedFood("mushroom")
        );
        await SetEaterFoodsAsync(
            sam,
            robin,
            CreateAvoidedFood("peanut"),
            CreateAvoidedFood("mushroom")
        );
        await SetEaterFoodsAsync(sam, ada, CreateAllergy("peanut"));
        var made = await CreateRecipeAsync(sam, "Stew", "1 cup mushrooms", "1/2 cup peanuts");

        var read = await Read(sam, made.Id);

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
        var sam = await App.CreateHouseholdAsync();
        var made = await CreateRecipeAsync(sam, "Noodles", "1/4 cup peanuts");

        var read = await Read(sam, made.Id);

        await Assert.That(read.FoodConflicts!).IsEmpty();
    }

    [Test]
    public async Task Another_household_s_list_never_shows_on_this_household_s_recipe()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        await SetEaterFoodsAsync(alex, await AddEater(alex, "Alex"), CreateAllergy("peanut"));
        var made = await CreateRecipeAsync(sam, "Noodles", "1/4 cup peanuts");

        var read = await Read(sam, made.Id);

        await Assert.That(read.FoodConflicts!).IsEmpty();
    }

    [Test]
    public async Task A_removed_eater_no_longer_conflicts()
    {
        var sam = await App.CreateHouseholdAsync();
        var robin = await AddEater(sam, "Robin");
        await SetEaterFoodsAsync(sam, robin, CreateAllergy("peanut"));
        var made = await CreateRecipeAsync(sam, "Noodles", "1/4 cup peanuts");

        await App.Send<Result>(new RemoveEater(sam, robin));
        var read = await Read(sam, made.Id);

        await Assert.That(read.FoodConflicts!).IsEmpty();
    }

    [Test]
    public async Task A_recipe_warns_of_a_food_that_only_a_recipe_linked_two_deep_has_naming_the_linking_line()
    {
        var sam = await App.CreateHouseholdAsync();
        await SetEaterFoodsAsync(sam, await AddEater(sam, "Sam"), CreateAllergy("peanut"));
        var sauce = await CreateRecipeAsync(sam, "Peanut sauce", "1/4 cup roasted peanuts");
        var satay = await App.CreateLinkingRecipeAsync(sam, "Satay", "1 cup dipping sauce", sauce);
        var bowl = await App.CreateLinkingRecipeAsync(sam, "Satay bowl", "4 skewers", satay);

        var read = await Read(sam, bowl.Id);

        var conflict = read.FoodConflicts!.Single();
        await Assert.That(conflict.FoodId).IsEqualTo("peanut");
        await Assert.That(conflict.LineIds).IsEquivalentTo([bowl.IngredientGroups[0].Lines[0].Id]);
    }
}
