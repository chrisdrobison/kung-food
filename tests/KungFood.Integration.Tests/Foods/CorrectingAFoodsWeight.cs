using FluentResults;
using KungFood.Application.Foods;
using KungFood.Application.Recipes;
using KungFood.Domain.Foods;
using KungFood.Domain.Households;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.UseCases;
using KungFood.Kitchen;
using KungFood.Repositories;

namespace KungFood.Integration.Tests.Foods;

public class CorrectingAFoodsWeight
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private static IngredientLineInput CreateLine(
        string text,
        long amount,
        string? unit,
        string food
    ) => new(text, amount, 1, unit, food, null, null, null);

    private async Task<Guid> CreateRecipeAsync(Caller who, params IngredientLineInput[] lines) =>
        (
            await App.Send<Result<Recipe>>(
                new CreateRecipe(
                    who,
                    "Weighed",
                    [new IngredientGroupInput(null, [.. lines])],
                    [new StepGroupInput(null, [new StepInput("Mix.")])]
                )
            )
        )
            .Value
            .Id;

    private async Task<IReadOnlyList<FoodWeight>> ListFoodWeightsAsync(Caller who, Guid recipeId) =>
        [
            .. (await App.Send<Result<Recipe>>(new GetRecipe(who, recipeId)))
                .Value.IngredientGroups.SelectMany(g => g.Lines)
                .Select(l => l.EstimatedWeight!),
        ];

    private Task<Result<HouseholdFoodWeight>> Set(
        Caller who,
        string food,
        string measure,
        string grams,
        string? preparation = null
    ) =>
        App.Send<Result<HouseholdFoodWeight>>(
            new SetHouseholdFoodWeight(who, food, measure, preparation, grams)
        );

    private Task<Result> Remove(Caller who, string food, string measure) =>
        App.Send<Result>(new RemoveHouseholdFoodWeight(who, food, measure, null));

    private Task<IReadOnlyList<HouseholdFoodWeight>> ListStoredWeightsAsync(Caller who) =>
        App.UsePortAsync<IHouseholdFoodWeightRepository, IReadOnlyList<HouseholdFoodWeight>>(r =>
            r.ListAsync(who.HouseholdId)
        );

    [Test]
    public async Task A_corrected_cup_of_flour_weighs_every_flour_line_of_the_household()
    {
        var sam = await App.CreateHouseholdAsync();
        var cups = await CreateRecipeAsync(
            sam,
            CreateLine("2 cups all-purpose flour", 2, "cup", "all-purpose flour")
        );
        var spoon = await CreateRecipeAsync(
            sam,
            CreateLine("1 tbsp all-purpose flour", 1, "tbsp", "all-purpose flour")
        );
        var before = (await ListFoodWeightsAsync(sam, cups)).Single();

        var saved = await Set(sam, "flour", "cup", "120");
        var after = (await ListFoodWeightsAsync(sam, cups)).Single();
        var inAnother = (await ListFoodWeightsAsync(sam, spoon)).Single();

        await Assert.That(saved.IsSuccess).IsTrue();
        await Assert.That(before.Grams).IsEqualTo(new Rational(250));
        await Assert.That(before.Source).IsEqualTo(WeightSource.Usda);
        await Assert.That(after.Grams).IsEqualTo(new Rational(240));
        await Assert.That(after.Source).IsEqualTo(WeightSource.Household);
        await Assert.That(after.Basis).IsEqualTo(new WeightBasis("cup", null, 120));
        await Assert.That(inAnother.Grams).IsEqualTo(new Rational(15, 2));
    }

    [Test]
    public async Task Only_the_household_that_corrected_it_sees_the_weight()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        var theirs = await CreateRecipeAsync(
            alex,
            CreateLine("2 cups all-purpose flour", 2, "cup", "all-purpose flour")
        );
        await Set(sam, "flour", "cup", "120");

        var seen = (await ListFoodWeightsAsync(alex, theirs)).Single();

        await Assert.That(seen.Grams).IsEqualTo(new Rational(250));
        await Assert.That(seen.Source).IsEqualTo(WeightSource.Usda);
        await Assert.That(await ListStoredWeightsAsync(alex)).IsEmpty();
    }

    [Test]
    public async Task A_count_weight_replaces_only_its_own_size()
    {
        var sam = await App.CreateHouseholdAsync();
        var recipe = await CreateRecipeAsync(
            sam,
            CreateLine("3 eggs", 3, null, "egg"),
            CreateLine("2 medium eggs", 2, null, "egg")
        );

        await Set(sam, "egg", "large", "56");
        var weights = await ListFoodWeightsAsync(sam, recipe);

        await Assert.That(weights[0].Grams).IsEqualTo(new Rational(168));
        await Assert.That(weights[0].Source).IsEqualTo(WeightSource.Household);
        await Assert.That(weights[1].Source).IsEqualTo(WeightSource.Usda);
    }

    [Test]
    public async Task A_tablespoon_weight_replaces_the_cup_weight_and_there_is_one_volume_weight()
    {
        var sam = await App.CreateHouseholdAsync();
        var recipe = await CreateRecipeAsync(sam, CreateLine("1 cup flour", 1, "cup", "flour"));
        await Set(sam, "flour", "cup", "120");

        await Set(sam, "flour", "tbsp", "8");
        var weight = (await ListFoodWeightsAsync(sam, recipe)).Single();

        await Assert.That(weight.Grams).IsEqualTo(new Rational(128));
        await Assert
            .That((await ListStoredWeightsAsync(sam)).Where(w => w.FoodId == "flour"))
            .HasSingleItem();
    }

    [Test]
    public async Task A_preparation_keeps_its_own_USDA_weight()
    {
        var sam = await App.CreateHouseholdAsync();
        var recipe = await CreateRecipeAsync(
            sam,
            CreateLine("1 cup chopped onion", 1, "cup", "onion")
        );

        await Set(sam, "onion", "cup", "100");
        var after = (await ListFoodWeightsAsync(sam, recipe)).Single();

        await Assert.That(after.Grams).IsEqualTo(new Rational(160));
        await Assert.That(after.Source).IsEqualTo(WeightSource.Usda);
    }

    [Test]
    public async Task Removing_the_weight_brings_USDAs_back_whatever_volume_measure_it_was_set_in()
    {
        var sam = await App.CreateHouseholdAsync();
        var recipe = await CreateRecipeAsync(
            sam,
            CreateLine("2 cups all-purpose flour", 2, "cup", "all-purpose flour")
        );
        await Set(sam, "flour", "tbsp", "8");

        var removed = await Remove(sam, "flour", "cup");
        var weight = (await ListFoodWeightsAsync(sam, recipe)).Single();
        var again = await Remove(sam, "flour", "cup");

        await Assert.That(removed.IsSuccess).IsTrue();
        await Assert.That(again.IsSuccess).IsTrue();
        await Assert.That(weight.Grams).IsEqualTo(new Rational(250));
        await Assert.That(await ListStoredWeightsAsync(sam)).IsEmpty();
    }

    [Test]
    public async Task An_implausible_weight_is_refused_and_nothing_changes()
    {
        var sam = await App.CreateHouseholdAsync();
        await Set(sam, "flour", "cup", "120");

        var tooMuch = await Set(sam, "flour", "cup", "1250");
        var tooLittle = await Set(sam, "egg", "large", "0");
        var kept = await ListStoredWeightsAsync(sam);

        await Assert.That(tooMuch.HasError<HouseholdFoodWeightOutOfRange>()).IsTrue();
        await Assert.That(tooLittle.HasError<HouseholdFoodWeightOutOfRange>()).IsTrue();
        await Assert
            .That(kept)
            .IsEquivalentTo([new HouseholdFoodWeight("flour", "cup", null, 120)]);
    }

    [Test]
    public async Task An_unknown_food_measure_preparation_or_number_is_refused()
    {
        var sam = await App.CreateHouseholdAsync();

        await Assert
            .That((await Set(sam, "no-such-food", "cup", "120")).HasError<NoSuchFood>())
            .IsTrue();
        await Assert
            .That((await Set(sam, "flour", "pinch", "1")).HasError<HouseholdFoodWeightInvalid>())
            .IsTrue();
        await Assert
            .That(
                (
                    await Set(sam, "flour", "cup", "120", "fluffy")
                ).HasError<HouseholdFoodWeightInvalid>()
            )
            .IsTrue();
        await Assert
            .That((await Set(sam, "flour", "cup", "120.55")).HasError<HouseholdFoodWeightInvalid>())
            .IsTrue();
        await Assert.That(await ListStoredWeightsAsync(sam)).IsEmpty();
    }
}
