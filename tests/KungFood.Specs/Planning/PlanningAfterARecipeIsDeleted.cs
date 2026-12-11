using FluentResults;
using KungFood.Application.Planning;
using KungFood.Application.Recipes;
using KungFood.Domain.Planning;
using KungFood.Specs.Eaters;
using KungFood.Specs.Imports;
using static KungFood.Specs.Planning.PlanningScenes;

namespace KungFood.Specs.Planning;

public class PlanningAfterARecipeIsDeleted
{
    [Test]
    public async Task A_planned_meal_whose_recipe_is_deleted_stays_and_says_the_recipe_is_gone_under_the_title_it_was_planned_with()
    {
        await using var system = await ImportsSystem.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var chili = await MakeRecipe(system, sam, "Chili");
        await PlanRecipe(system, sam, chili, Day(1), 2, 1);

        await system.Send<Result>(new DeleteRecipe(sam.Caller, chili.Id));

        var meal = MealOn(await Read(system, sam), Day(1), 0);
        await Assert.That(meal.RecipeGone).IsTrue();
        await Assert.That(meal.Title).IsEqualTo("Chili");
        await Assert.That(meal.Meal.RecipeId).IsEqualTo(chili.Id);
    }

    [Test]
    public async Task A_gone_recipes_meal_can_still_be_removed_changed_and_moved()
    {
        await using var system = await ImportsSystem.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var chili = await MakeRecipe(system, sam, "Chili");
        await PlanRecipe(system, sam, chili, Day(1));
        await system.Send<Result>(new DeleteRecipe(sam.Caller, chili.Id));
        var meal = MealOn(await Read(system, sam), Day(1), 0).Meal;

        var moved = await Place(system, sam, meal.Id, Day(2), 0);
        var removed = await system.Send<Result<WeekPlanView>>(
            new RemovePlannedMeal(sam.Caller, Week, meal.Id)
        );

        await Assert.That(moved.IsSuccess).IsTrue();
        await Assert.That(removed.IsSuccess).IsTrue();
        await Assert.That((await Read(system, sam)).Meals).IsEmpty();
    }

    [Test]
    public async Task A_recipe_that_is_deleted_cannot_be_planned_and_is_no_longer_next_planned()
    {
        await using var system = await ImportsSystem.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var chili = await MakeRecipe(system, sam, "Chili");
        await PlanRecipe(system, sam, chili, Day(1));
        await system.Send<Result>(new DeleteRecipe(sam.Caller, chili.Id));

        var planned = await PlanRecipe(system, sam, chili, Day(2));
        var next = await system.Send<Result<DateOnly?>>(
            new GetNextPlanned(sam.Caller, chili.Id, Week)
        );

        await Assert.That(planned.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(next.HasError<NoSuchRecipe>()).IsTrue();
    }

    [Test]
    public async Task A_renamed_recipe_shows_its_new_title_on_the_meal()
    {
        await using var system = await ImportsSystem.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var chili = await MakeRecipe(system, sam, "Chili");
        await PlanRecipe(system, sam, chili, Day(1));

        await system.Send<Result<KungFood.Domain.Recipes.Recipe>>(
            new UpdateRecipe(sam.Caller, chili.Id, chili.Version, "Chili con carne", [], [])
        );

        var meal = MealOn(await Read(system, sam), Day(1), 0);
        await Assert.That(meal.Title).IsEqualTo("Chili con carne");
        await Assert.That(meal.RecipeGone).IsFalse();
    }
}
