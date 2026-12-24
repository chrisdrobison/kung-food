using FluentResults;
using KungFood.Application.Planning;
using KungFood.Application.Recipes;
using KungFood.Application.Shopping;
using KungFood.Domain.Households;
using KungFood.Domain.Pantry;
using KungFood.Domain.Recipes;
using KungFood.Domain.Shopping;
using KungFood.Integration.Tests.Pantry;
using KungFood.Integration.Tests.Shopping;
using KungFood.Integration.Tests.UseCases;
using KungFood.Kitchen;
using KungFood.Testing;
using static KungFood.Integration.Tests.Planning.PlanningScenes;
using Shop = KungFood.Integration.Tests.Shopping.ShoppingScenes;

namespace KungFood.Integration.Tests.Planning;

public class PreviewingAWeekOnTheShoppingList
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private Task<Result<WeekShoppingPreview>> Preview(
        Caller who,
        IEnumerable<Guid> mealIds,
        bool leaveOutPantry = false,
        Guid? recipeId = null
    ) =>
        App.Send<Result<WeekShoppingPreview>>(
            new PreviewWeekOnShoppingList(who, Week, [.. mealIds], leaveOutPantry, recipeId)
        );

    private async Task<Guid[]> GetMealIdsAsync(Caller who) =>
        [.. (await App.Read(who)).Meals.Select(m => m.Meal.Id)];

    private Task<Recipe> CreateBreadAsync(Caller who) =>
        App.MakeRecipeWith(who, "Bread", Shop.CreateLine("200 g flour", 200, "g", "flour"));

    private Task<Recipe> CreateSoupAsync(Caller who) =>
        App.MakeRecipeWith(who, "Soup", Shop.CreateLine("2 lemons", 2, null, "lemon"));

    [Test]
    public async Task The_preview_merges_the_meals_into_the_list_and_changes_neither_list_week_nor_notices()
    {
        var sam = await App.CreateHouseholdAsync();
        var bread = await CreateBreadAsync(sam);
        await App.Plan(sam, bread, GetDay(1));
        await Shop.AddByHand(App, sam, "100 g flour");
        await Shop.AddByHand(App, sam, "oat milk");
        var before = await Shop.GetShoppingListAsync(App, sam);
        var noticesBefore = App.Notices.GetNoticesSentTo(sam.HouseholdId).Count;

        var preview = (await Preview(sam, await GetMealIdsAsync(sam))).Value;

        var flour = preview.List.FindItem("flour");
        await Assert
            .That(flour.Amount.Parts.Single())
            .IsEqualTo(Quantity.Exact(new Rational(300), Unit.Gram));
        await Assert.That(preview.Changed).IsEquivalentTo([flour.Item.Id]);
        await Assert.That(preview.ChangedByRecipe).IsEmpty();
        var thing = preview.Things.Single().Things.Single();
        await Assert
            .That(thing.Amount.Parts.Single())
            .IsEqualTo(Quantity.Exact(new Rational(200), Unit.Gram));
        await Assert.That(thing.LineIds).IsEquivalentTo([bread.IngredientGroups[0].Lines[0].Id]);
        await Assert.That(preview.Stocked).IsFalse();
        await Assert.That(preview.LeftOut).IsEmpty();
        var after = await Shop.GetShoppingListAsync(App, sam);
        await Assert.That(after.Version).IsEqualTo(before.Version);
        await Assert.That(preview.List.Version).IsEqualTo(before.Version);
        await Assert
            .That(after.GetItems().Select(i => i.Item.Id))
            .IsEquivalentTo(before.GetItems().Select(i => i.Item.Id));
        await Assert.That(after.FindItem("flour").Item.Contributions.Count).IsEqualTo(1);
        await Assert
            .That(App.Notices.GetNoticesSentTo(sam.HouseholdId).Count)
            .IsEqualTo(noticesBefore);
        var week = await App.Read(sam);
        await Assert.That(week.AddedToShoppingAt).IsNull();
        await Assert.That(week.Meals.Single().Shopped).IsFalse();
    }

    [Test]
    public async Task A_held_recipe_alone_is_what_the_recipe_changes()
    {
        var sam = await App.CreateHouseholdAsync();
        var bread = await CreateBreadAsync(sam);
        var soup = await CreateSoupAsync(sam);
        await App.Plan(sam, bread, GetDay(1));

        var preview = (await Preview(sam, await GetMealIdsAsync(sam), recipeId: soup.Id)).Value;

        await Assert.That(preview.Changed).IsEquivalentTo([preview.List.FindItem("flour").Item.Id]);
        await Assert
            .That(preview.ChangedByRecipe)
            .IsEquivalentTo([preview.List.FindItem("lemon").Item.Id]);
        await Assert
            .That(preview.Things.SelectMany(a => a.Things).Select(t => t.FoodId!))
            .IsEquivalentTo(["flour"]);
    }

    [Test]
    public async Task A_week_already_added_changes_nothing()
    {
        var sam = await App.CreateHouseholdAsync();
        var bread = await CreateBreadAsync(sam);
        await App.Plan(sam, bread, GetDay(1));
        var ids = await GetMealIdsAsync(sam);
        await App.Send<Result<WeekAddedToShoppingList>>(new AddWeekToShoppingList(sam, Week, ids));

        var preview = (await Preview(sam, ids)).Value;

        await Assert.That(preview.Changed).IsEmpty();
    }

    [Test]
    public async Task A_changed_amount_is_changed_by_a_week_that_adds_to_it_and_not_by_one_that_adds_nothing()
    {
        var sam = await App.CreateHouseholdAsync();
        var bread = await CreateBreadAsync(sam);
        await App.Plan(sam, bread, GetDay(1));
        var ids = await GetMealIdsAsync(sam);
        await Shop.AddByHand(App, sam, "100 g flour");
        var flour = (await Shop.GetShoppingListAsync(App, sam)).FindItem("flour").Item;
        await App.Send<Result<ShoppingListView>>(
            new ChangeShoppingItemAmount(sam, flour.Id, 500, 1, null, null, "g")
        );

        var adding = (await Preview(sam, ids)).Value;
        await App.Send<Result<WeekAddedToShoppingList>>(new AddWeekToShoppingList(sam, Week, ids));
        await App.Send<Result<ShoppingListView>>(
            new ChangeShoppingItemAmount(sam, flour.Id, 500, 1, null, null, "g")
        );
        var addingNothing = (await Preview(sam, ids)).Value;

        await Assert.That(adding.Changed).IsEquivalentTo([flour.Id]);
        await Assert.That(adding.List.FindItem("flour").Needed).IsNull();
        await Assert.That(addingNothing.Changed).IsEmpty();
        await Assert
            .That(addingNothing.List.FindItem("flour").Amount.Parts.Single())
            .IsEqualTo(Quantity.Exact(new Rational(500), Unit.Gram));
    }

    [Test]
    public async Task With_the_pantry_left_out_the_foods_on_hand_are_not_needed_and_are_named()
    {
        var sam = await App.CreateHouseholdAsync();
        var bread = await CreateBreadAsync(sam);
        await App.Plan(sam, bread, GetDay(1));
        var cupboard = (await App.AddLocation(sam, "Cupboard")).Value.Locations.Single();
        await App.Stock(sam, cupboard.Id, "flour");

        var preview = (await Preview(sam, await GetMealIdsAsync(sam), leaveOutPantry: true)).Value;

        await Assert.That(preview.Stocked).IsTrue();
        await Assert.That(preview.Things).IsEmpty();
        await Assert.That(preview.List.GetItems()).IsEmpty();
        await Assert.That(preview.LeftOut).IsEquivalentTo([new LeftOutFood("Flour", false)]);
    }

    [Test]
    public async Task No_meals_and_a_meal_of_a_deleted_recipe_need_nothing()
    {
        var sam = await App.CreateHouseholdAsync();
        var bread = await CreateBreadAsync(sam);
        await App.Plan(sam, bread, GetDay(1));
        var ids = await GetMealIdsAsync(sam);
        await App.Send<Result>(new DeleteRecipe(sam, bread.Id));

        var none = await Preview(sam, []);
        var gone = await Preview(sam, ids);

        await Assert.That(none.Value.Things).IsEmpty();
        await Assert.That(gone.Value.Things).IsEmpty();
    }

    [Test]
    public async Task Another_households_meal_and_recipe_are_refused()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        var bread = await CreateBreadAsync(sam);
        await App.Plan(sam, bread, GetDay(1));

        var meal = await Preview(alex, await GetMealIdsAsync(sam));
        var recipe = await Preview(alex, [], recipeId: bread.Id);

        await Assert.That(meal.HasError<NoSuchPlannedMeal>()).IsTrue();
        await Assert.That(recipe.HasError<NoSuchRecipe>()).IsTrue();
    }
}
