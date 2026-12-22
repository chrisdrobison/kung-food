using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Domain.Households;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.UseCases;
using KungFood.Kitchen;

namespace KungFood.Integration.Tests.Recipes;

public class WeighingFoodsOnRecipes
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private IngredientLineInput CreateLine(
        string text,
        long? amount,
        string? unit,
        string food,
        long? amountTo = null
    ) =>
        new(
            text,
            amount,
            amount is null ? null : 1,
            unit,
            food,
            null,
            amountTo,
            amountTo is null ? null : 1
        );

    private async Task<Recipe> CreateRecipeAsync(Caller who, params IngredientLineInput[] lines) =>
        (
            await App.Send<Result<Recipe>>(
                new CreateRecipe(
                    who,
                    "Weighed",
                    [new IngredientGroupInput(null, [.. lines])],
                    [new StepGroupInput(null, [new StepInput("Mix.")])]
                )
            )
        ).Value;

    private async Task<IReadOnlyList<IngredientLine>> ReadLines(Caller who, Guid id) =>
        (await App.Send<Result<Recipe>>(new GetRecipe(who, id)))
            .Value.IngredientGroups.SelectMany(g => g.Lines)
            .ToList();

    private async Task AssertWeighsAsync(IngredientLine line, Rational grams)
    {
        await Assert.That(line.EstimatedWeight).IsNotNull().Because(line.Text);
        await Assert.That(line.EstimatedWeight!.Grams).IsEqualTo(grams).Because(line.Text);
        await Assert.That(line.EstimatedWeight.GramsTo).IsNull().Because(line.Text);
        await Assert.That(line.EstimatedWeight.Estimated).IsTrue().Because(line.Text);
    }

    [Test]
    public async Task Two_cups_of_all_purpose_flour_weigh_250_grams_from_USDAs_125_a_cup()
    {
        var sam = await App.CreateHouseholdAsync();
        var made = await CreateRecipeAsync(
            sam,
            CreateLine("2 cups all-purpose flour", 2, "cup", "all-purpose flour")
        );

        var lines = await ReadLines(sam, made.Id);

        await AssertWeighsAsync(lines.Single(), 250);
    }

    [Test]
    public async Task A_weight_the_line_states_is_not_an_estimate_and_is_left_to_the_line()
    {
        var sam = await App.CreateHouseholdAsync();
        var made = await CreateRecipeAsync(
            sam,
            CreateLine("200 g flour", 200, "g", "flour"),
            CreateLine("1 lb butter", 1, "lb", "butter")
        );

        var lines = await ReadLines(sam, made.Id);

        await Assert.That(lines.Select(l => l.KnownFood!.Id)).IsEquivalentTo(["flour", "butter"]);
        await Assert.That(lines.Where(l => l.EstimatedWeight is not null)).IsEmpty();
    }
}
