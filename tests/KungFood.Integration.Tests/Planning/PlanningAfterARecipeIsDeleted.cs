using FluentResults;
using KungFood.Application.Planning;
using KungFood.Application.Recipes;
using KungFood.Integration.Tests.UseCases;
using static KungFood.Integration.Tests.Planning.PlanningScenes;

namespace KungFood.Integration.Tests.Planning;

public class PlanningAfterARecipeIsDeleted
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task A_planned_meal_whose_recipe_is_deleted_stays_and_says_the_recipe_is_gone_under_the_title_it_was_planned_with()
    {
        var sam = await App.CreateHouseholdAsync();
        var chili = await App.CreateRecipeAsync(sam, "Chili");
        await App.Plan(sam, chili, GetDay(1), 2, 1);

        await App.Send<Result>(new DeleteRecipe(sam, chili.Id));

        var meal = (await App.Read(sam)).GetMealOn(GetDay(1), 0);
        await Assert.That(meal.RecipeGone).IsTrue();
        await Assert.That(meal.Title).IsEqualTo("Chili");
        await Assert.That(meal.Meal.RecipeId).IsEqualTo(chili.Id);
    }

    [Test]
    public async Task A_gone_recipes_meal_can_still_be_moved_and_removed()
    {
        var sam = await App.CreateHouseholdAsync();
        var chili = await App.CreateRecipeAsync(sam, "Chili");
        await App.Plan(sam, chili, GetDay(1));
        await App.Send<Result>(new DeleteRecipe(sam, chili.Id));
        var meal = await App.GetOnlyMealOnAsync(sam, GetDay(1));

        var changed = await App.Change(sam, meal, 2, 1, null, "Still wanted");
        var moved = await App.Place(sam, meal, GetDay(2), 0);
        var removed = await App.Remove(sam, meal);

        await Assert.That(changed.IsSuccess).IsTrue();
        await Assert
            .That(changed.Value.GetMealOn(GetDay(1), 0).Meal.Note)
            .IsEqualTo("Still wanted");
        await Assert.That(moved.IsSuccess).IsTrue();
        await Assert.That(removed.IsSuccess).IsTrue();
        await Assert.That((await App.Read(sam)).Meals).IsEmpty();
    }

    [Test]
    public async Task A_recipe_that_is_deleted_cannot_be_planned_and_has_no_next_planned_day()
    {
        var sam = await App.CreateHouseholdAsync();
        var chili = await App.CreateRecipeAsync(sam, "Chili");
        await App.Plan(sam, chili, GetDay(1));
        await App.Send<Result>(new DeleteRecipe(sam, chili.Id));

        var planned = await App.Plan(sam, chili, GetDay(2));
        var next = await App.Send<Result<DateOnly?>>(new GetNextPlannedDay(sam, chili.Id, Week));

        await Assert.That(planned.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(next.HasError<NoSuchRecipe>()).IsTrue();
    }

    [Test]
    public async Task A_renamed_recipe_shows_its_new_title_on_the_meal()
    {
        var sam = await App.CreateHouseholdAsync();
        var chili = await App.CreateRecipeAsync(sam, "Chili");
        await App.Plan(sam, chili, GetDay(1));

        await App.Send<Result<KungFood.Domain.Recipes.Recipe>>(
            new UpdateRecipe(sam, chili.Id, chili.Version, "Chili con carne", [], [])
        );

        var meal = (await App.Read(sam)).GetMealOn(GetDay(1), 0);
        await Assert.That(meal.Title).IsEqualTo("Chili con carne");
        await Assert.That(meal.RecipeGone).IsFalse();
    }
}
