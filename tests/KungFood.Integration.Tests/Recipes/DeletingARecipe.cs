using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Domain.Households;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.Recipes;

public class DeletingARecipe
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private static IngredientGroupDraft[] Eggs() =>
        [
            new IngredientGroupDraft(
                null,
                [new IngredientLineDraft("2 eggs", 2, 1, null, "eggs", null)]
            ),
        ];

    private static StepGroupDraft[] Whisk() => [new StepGroupDraft(null, [new("Whisk.")])];

    private async Task<Recipe> WrittenAsync(Caller who) =>
        (await App.Send<Result<Recipe>>(new CreateRecipe(who, "Omelette", Eggs(), Whisk()))).Value;

    private Task<Result> DeleteAsync(Caller who, Guid recipeId) =>
        App.Send<Result>(new DeleteRecipe(who, recipeId));

    private async Task<int> RecipeCountAsync(Caller who) =>
        (await App.Send<Result<IReadOnlyList<RecipeListing>>>(new ListRecipes(who))).Value.Count;

    [Test]
    public async Task Deleting_a_recipe_written_by_hand_removes_it_and_its_history()
    {
        var sam = await App.NewHouseholdAsync();
        var recipe = await WrittenAsync(sam);
        await App.Send<Result<Recipe>>(
            new UpdateRecipe(sam, recipe.Id, 1, "Omelette 2", Eggs(), Whisk())
        );

        var deleted = await DeleteAsync(sam, recipe.Id);

        await Assert.That(deleted.IsSuccess).IsTrue();
        await Assert.That(await RecipeCountAsync(sam)).IsEqualTo(0);
        var read = await App.Send<Result<Recipe>>(new GetRecipe(sam, recipe.Id));
        await Assert.That(read.HasError<NoSuchRecipe>()).IsTrue();
        var versions = await App.Send<Result<IReadOnlyList<RecipeVersionListing>>>(
            new ListRecipeVersions(sam, recipe.Id)
        );
        await Assert.That(versions.HasError<NoSuchRecipe>()).IsTrue();
    }

    [Test]
    public async Task Another_households_recipe_and_one_that_does_not_exist_are_not_found_and_nothing_is_removed()
    {
        var (sam, alex) = await App.TwoHouseholdsAsync();
        var recipe = await WrittenAsync(sam);

        var theirs = await DeleteAsync(alex, recipe.Id);
        var missing = await DeleteAsync(sam, Guid.NewGuid());

        await Assert.That(theirs.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(missing.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(await RecipeCountAsync(sam)).IsEqualTo(1);
    }
}
