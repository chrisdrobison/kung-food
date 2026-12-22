using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Domain.Households;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.Recipes;

public class ReadingARecipeAtAScale
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private IngredientLineInput CreateLine(
        string text,
        long? amount,
        string? unit,
        string? food,
        string? note = null
    ) => new(text, amount, amount is null ? null : 1, unit, food, note);

    private async Task<Recipe> CreateRecipeAsync(Caller who, YieldInput? yield) =>
        (
            await App.Send<Result<Recipe>>(
                new CreateRecipe(
                    who,
                    "Pancakes",
                    [
                        new IngredientGroupInput(
                            "Batter",
                            [
                                CreateLine(
                                    "2 cups all-purpose flour",
                                    2,
                                    "cup",
                                    "all-purpose flour"
                                ),
                                CreateLine("3 eggs", 3, null, "eggs", "beaten"),
                                CreateLine("salt to taste", null, null, null),
                            ]
                        ),
                    ],
                    [new StepGroupInput(null, [new StepInput("Mix.")])],
                    Facts: new RecipeFactsInput(yield, Notes: ["Best warm."], Tags: ["breakfast"])
                )
            )
        ).Value;

    private async Task<(Caller, Recipe)> StartAsync(YieldInput? yield = null)
    {
        var sam = await App.CreateHouseholdAsync();
        return (sam, await CreateRecipeAsync(sam, yield));
    }

    private string[] GetShownAmounts(ScaledRecipe scaled) =>
        [.. scaled.IngredientGroups.SelectMany(g => g.Lines).Select(l => $"{l.Amount}|{l.Label}")];

    [Test]
    public async Task With_no_scale_the_recipe_is_as_written_in_US_units()
    {
        var (sam, made) = await StartAsync();

        var read = await App.Send<Result<ScaledRecipe>>(new GetScaledRecipe(sam, made.Id));

        await Assert.That(read.IsSuccess).IsTrue();
        await Assert
            .That(GetShownAmounts(read.Value))
            .IsEquivalentTo(["2 cups|all-purpose flour", "3|eggs, beaten", "|salt to taste"]);
        await Assert.That(read.Value.Scale.ToString()).IsEqualTo("1");
        await Assert.That(read.Value.Recipe.Title).IsEqualTo("Pancakes");
    }

    [Test]
    public async Task A_scale_of_three_halves_is_exact_and_shown_by_the_kitchen_engine()
    {
        var (sam, made) = await StartAsync();

        var read = await App.Send<Result<ScaledRecipe>>(
            new GetScaledRecipe(sam, made.Id, Scale: "3/2")
        );

        await Assert.That(read.Value.Scale.ToString()).IsEqualTo("3/2");
        await Assert.That(GetShownAmounts(read.Value)[0]).IsEqualTo("3 cups|all-purpose flour");
        await Assert.That(GetShownAmounts(read.Value)[1]).IsEqualTo("4½|eggs, beaten");
    }

    [Test]
    [Arguments("2", "2")]
    [Arguments("1.5", "3/2")]
    [Arguments("1 1/2", "3/2")]
    public async Task A_scale_may_be_a_whole_number_a_decimal_or_a_mixed_number(
        string text,
        string exact
    )
    {
        var (sam, made) = await StartAsync();

        var read = await App.Send<Result<ScaledRecipe>>(
            new GetScaledRecipe(sam, made.Id, Scale: text)
        );

        await Assert.That(read.Value.Scale.ToString()).IsEqualTo(exact);
    }

    [Test]
    [Arguments("abc")]
    [Arguments("")]
    [Arguments("0")]
    [Arguments("-2")]
    [Arguments("1/0")]
    [Arguments("2000000")]
    public async Task A_scale_that_is_not_an_amount_above_zero_is_refused_with_a_reason(string text)
    {
        var (sam, made) = await StartAsync();

        var read = await App.Send<Result<ScaledRecipe>>(
            new GetScaledRecipe(sam, made.Id, Scale: text)
        );

        await Assert.That(read.HasError<RecipeScaleInvalid>()).IsTrue();
        await Assert.That(read.Errors[0].Message).Contains("3/2");
    }

    [Test]
    public async Task Servings_scale_by_the_yield_and_the_yield_is_shown_scaled()
    {
        var (sam, made) = await StartAsync(new YieldInput(4, 1, null, null, "servings"));

        var read = await App.Send<Result<ScaledRecipe>>(
            new GetScaledRecipe(sam, made.Id, Servings: "6")
        );

        await Assert.That(read.Value.Scale.ToString()).IsEqualTo("3/2");
        await Assert.That(read.Value.YieldText).IsEqualTo("6 servings");
        await Assert.That(GetShownAmounts(read.Value)[0]).IsEqualTo("3 cups|all-purpose flour");
    }

    [Test]
    public async Task Servings_for_a_recipe_with_no_yield_amount_or_with_a_scale_as_well_are_refused()
    {
        var (sam, made) = await StartAsync();
        var (sam2, withYield) = await StartAsync(new YieldInput(4, 1, null, null, "servings"));

        var noYield = await App.Send<Result<ScaledRecipe>>(
            new GetScaledRecipe(sam, made.Id, Servings: "6")
        );
        var both = await App.Send<Result<ScaledRecipe>>(
            new GetScaledRecipe(sam2, withYield.Id, Scale: "2", Servings: "6")
        );
        var zero = await App.Send<Result<ScaledRecipe>>(
            new GetScaledRecipe(sam2, withYield.Id, Servings: "0")
        );

        await Assert.That(noYield.HasError<RecipeScaleInvalid>()).IsTrue();
        await Assert.That(noYield.Errors[0].Message).Contains("yield");
        await Assert.That(both.HasError<RecipeScaleInvalid>()).IsTrue();
        await Assert.That(zero.HasError<RecipeScaleInvalid>()).IsTrue();
    }

    [Test]
    public async Task Metric_units_show_volumes_in_millilitres()
    {
        var (sam, made) = await StartAsync();

        var read = await App.Send<Result<ScaledRecipe>>(
            new GetScaledRecipe(sam, made.Id, Units: RecipeUnits.Metric)
        );

        await Assert.That(GetShownAmounts(read.Value)[0]).IsEqualTo("475 mL|all-purpose flour");
    }

    [Test]
    public async Task Weight_units_show_an_estimate_from_average_weights_marked_as_one()
    {
        var (sam, made) = await StartAsync();

        var read = await App.Send<Result<ScaledRecipe>>(
            new GetScaledRecipe(sam, made.Id, Units: RecipeUnits.Weight)
        );

        await Assert.That(GetShownAmounts(read.Value)[0]).IsEqualTo("~250 g|all-purpose flour");
        await Assert.That(read.Value.IngredientGroups[0].Lines[0].Estimate).IsTrue();
        await Assert.That(read.Value.HasEstimates).IsTrue();
    }

    [Test]
    public async Task Another_household_does_not_find_the_recipe()
    {
        var (sam, made) = await StartAsync();
        var alex = await App.CreateHouseholdAsync();

        var read = await App.Send<Result<ScaledRecipe>>(new GetScaledRecipe(alex, made.Id));

        await Assert.That(read.HasError<NoSuchRecipe>()).IsTrue();
    }
}
