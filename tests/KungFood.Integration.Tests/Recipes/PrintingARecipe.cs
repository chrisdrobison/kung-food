using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Domain.Households;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.Recipes;

public class PrintingARecipe
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private async Task<(Caller, Recipe)> MakeRecipeAsync()
    {
        var sam = await App.CreateHouseholdAsync();
        var made = await App.Send<Result<Recipe>>(
            new CreateRecipe(
                sam,
                "Pancakes",
                [
                    new IngredientGroupInput(
                        null,
                        [new IngredientLineInput("1 cup flour", 1, 1, "cup", "flour", null)]
                    ),
                ],
                [new StepGroupInput(null, [new StepInput("Mix.")])],
                Facts: new RecipeFactsInput(new YieldInput(4, 1, null, null, "servings"))
            )
        );
        return (sam, made.Value);
    }

    [Test]
    public async Task The_latest_version_is_printed_at_the_scale_with_its_foods_weighed()
    {
        var (sam, made) = await MakeRecipeAsync();
        await App.Send<Result<Recipe>>(
            new UpdateRecipe(
                sam,
                made.Id,
                made.Version,
                "Crepes",
                [
                    new IngredientGroupInput(
                        "Batter",
                        [
                            new IngredientLineInput(
                                "2 cups all-purpose flour",
                                2,
                                1,
                                "cup",
                                "all-purpose flour",
                                null
                            ),
                        ]
                    ),
                ],
                [new StepGroupInput(null, [new StepInput("Mix.")])],
                new RecipeFactsInput(new YieldInput(4, 1, null, null, "servings"))
            )
        );

        var read = await App.Send<Result<PrintableRecipe>>(
            new GetPrintableRecipe(sam, made.Id, "3/2", RecipeAmountView.Grams)
        );

        var printed = read.Value;
        await Assert.That(printed.Recipe.Title).IsEqualTo("Crepes");
        await Assert.That(printed.Recipe.Photo).IsNull();
        await Assert.That(printed.Factor.ToString()).IsEqualTo("3/2");
        await Assert
            .That(RecipeScaling.FormatYield(printed.Recipe.Yield, printed.Factor))
            .IsEqualTo("6 servings");
        var line = printed.IngredientGroups.Single().Lines.Single();
        await Assert.That(line.Amount).StartsWith("~");
        await Assert.That(line.Estimate).IsTrue();
    }

    [Test]
    public async Task A_scale_as_fine_as_the_recipe_page_can_work_out_is_printed()
    {
        var (sam, made) = await MakeRecipeAsync();

        var read = await App.Send<Result<PrintableRecipe>>(
            new GetPrintableRecipe(sam, made.Id, "1000000000/136077711")
        );

        await Assert.That(read.IsSuccess).IsTrue();
        await Assert.That(read.Value.Factor.ToString()).IsEqualTo("1000000000/136077711");
    }

    [Test]
    public async Task Another_households_recipe_and_a_scale_that_cannot_be_used_are_refused()
    {
        var (sam, made) = await MakeRecipeAsync();
        var alex = await App.CreateHouseholdAsync();

        var theirs = await App.Send<Result<PrintableRecipe>>(new GetPrintableRecipe(alex, made.Id));
        var bad = await App.Send<Result<PrintableRecipe>>(
            new GetPrintableRecipe(sam, made.Id, "abc")
        );

        await Assert.That(theirs.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(bad.HasError<RecipeScaleInvalid>()).IsTrue();
    }
}
