using FluentResults;
using KungFood.Application.Planning;
using KungFood.Application.Recipes;
using KungFood.Domain.Households;
using KungFood.Domain.Live;
using KungFood.Domain.Pantry;
using KungFood.Domain.Planning;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.Pantry;
using KungFood.Integration.Tests.Shopping;
using KungFood.Integration.Tests.UseCases;
using KungFood.Kitchen;
using KungFood.Testing;
using static KungFood.Integration.Tests.Planning.PlanningScenes;
using Shop = KungFood.Integration.Tests.Shopping.ShoppingScenes;

namespace KungFood.Integration.Tests.Planning;

public class AddingAWeekToTheShoppingList
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private Task<Result<WeekAddedToShoppingList>> AddWeek(
        Caller who,
        IEnumerable<Guid> mealIds,
        DateOnly? week = null,
        bool leaveOutPantry = false,
        params Guid[] leftOut
    ) =>
        App.Send<Result<WeekAddedToShoppingList>>(
            new AddWeekToShoppingList(who, week ?? Week, [.. mealIds], leaveOutPantry, leftOut)
        );

    private async Task<Guid[]> GetMealIdsAsync(Caller who) =>
        [.. (await App.Read(who)).Meals.Select(m => m.Meal.Id)];

    private static Task<Recipe> CreateFlourRecipeAsync(
        UseCaseSystem app,
        Caller who,
        string title = "Bread"
    ) => app.MakeRecipeWith(who, title, Shop.CreateLine("2 cups flour", 2, "cup", "flour"));

    [Test]
    public async Task Two_recipes_land_on_the_list_each_item_naming_its_recipe_in_one_version_step_and_one_notice()
    {
        var sam = await App.CreateHouseholdAsync();
        var soup = await App.MakeRecipeWith(
            sam,
            "Soup",
            Shop.CreateLine("100 g flour", 100, "g", "flour")
        );
        var bread = await App.MakeRecipeWith(
            sam,
            "Bread",
            Shop.CreateLine("200 g flour", 200, "g", "flour")
        );
        await App.Plan(sam, soup, GetDay(1));
        await App.Plan(sam, bread, GetDay(3));
        await Shop.AddByHand(App, sam, "oat milk");
        var before = await Shop.GetShoppingListAsync(App, sam);
        var noticesBefore = App.Notices.GetNoticesSentTo(sam.HouseholdId).Count;

        var added = await AddWeek(sam, await GetMealIdsAsync(sam));

        var list = await Shop.GetShoppingListAsync(App, sam);
        await Assert.That(added.IsSuccess).IsTrue();
        await Assert.That(added.Value.RecipesAdded).IsEqualTo(2);
        await Assert.That(added.Value.ReplacedRecipeIds).IsEmpty();
        await Assert.That(list.Version).IsEqualTo(before.Version + 1);
        await Assert.That(added.Value.ShoppingListVersion).IsEqualTo(list.Version);
        await Assert
            .That(list.FindItem("flour").GetRecipeTitles())
            .IsEquivalentTo(["Soup", "Bread"]);
        await Assert
            .That(App.Notices.GetNoticesSentTo(sam.HouseholdId).Skip(noticesBefore))
            .IsEquivalentTo([
                new HouseholdNotice(sam.HouseholdId, LiveEntity.ShoppingList, list.Version),
            ]);
    }

    [Test]
    public async Task A_recipe_planned_twice_goes_on_once_at_the_exact_sum_of_its_scales()
    {
        var sam = await App.CreateHouseholdAsync();
        var bread = await App.MakeRecipeWith(
            sam,
            "Bread",
            Shop.CreateLine("1 1/2 cups flour", 3, "cup", "flour", 2)
        );
        await App.Plan(sam, bread, GetDay(1));
        await App.Plan(sam, bread, GetDay(4), 2, 1);

        var added = await AddWeek(sam, await GetMealIdsAsync(sam));

        var flour = (await Shop.GetShoppingListAsync(App, sam)).FindItem("flour");
        await Assert.That(added.Value.RecipesAdded).IsEqualTo(1);
        await Assert.That(flour.Item.Contributions.Single().Scale).IsEqualTo(new Rational(3));
        await Assert
            .That(flour.Amount.Parts.Single())
            .IsEqualTo(Quantity.Exact(new Rational(9, 2), Unit.Cup));
    }

    [Test]
    public async Task Only_the_named_meals_go_on()
    {
        var sam = await App.CreateHouseholdAsync();
        var soup = await App.MakeRecipeWith(
            sam,
            "Soup",
            Shop.CreateLine("2 lemons", 2, null, "lemon")
        );
        var bread = await App.MakeRecipeWith(
            sam,
            "Bread",
            Shop.CreateLine("200 g flour", 200, "g", "flour")
        );
        await App.Plan(sam, soup, GetDay(0));
        await App.Plan(sam, bread, GetDay(3));
        var future = await App.GetOnlyMealOnAsync(sam, GetDay(3));

        var added = await AddWeek(sam, [future]);

        await Assert.That(added.Value.RecipesAdded).IsEqualTo(1);
        await Assert
            .That((await Shop.GetShoppingListAsync(App, sam)).GetFoodIds())
            .IsEquivalentTo(["flour"]);
    }

    [Test]
    public async Task A_recipe_already_on_the_list_has_its_share_replaced_not_added_to_and_is_named_in_the_answer()
    {
        var sam = await App.CreateHouseholdAsync();
        var bread = await CreateFlourRecipeAsync(App, sam);
        await Shop.AddRecipe(App, sam, bread);
        await App.Plan(sam, bread, GetDay(2), 2, 1);

        var added = await AddWeek(sam, await GetMealIdsAsync(sam));

        var flour = (await Shop.GetShoppingListAsync(App, sam)).FindItem("flour");
        await Assert.That(added.Value.ReplacedRecipeIds).IsEquivalentTo([bread.Id]);
        await Assert.That(flour.Item.Contributions.Count).IsEqualTo(1);
        await Assert
            .That(flour.Amount.Parts.Single())
            .IsEqualTo(Quantity.Exact(new Rational(4), Unit.Cup));
    }

    [Test]
    public async Task Eating_out_and_a_deleted_recipe_are_skipped_and_the_answer_counts_only_what_went_on()
    {
        var sam = await App.CreateHouseholdAsync();
        var bread = await CreateFlourRecipeAsync(App, sam);
        var gone = await App.MakeRecipeWith(
            sam,
            "Gone",
            Shop.CreateLine("2 lemons", 2, null, "lemon")
        );
        await App.Plan(sam, bread, GetDay(0));
        await App.Plan(sam, gone, GetDay(1));
        await App.PlanEatingOut(sam, GetDay(2));
        await App.Send<Result>(new DeleteRecipe(sam, gone.Id));

        var added = await AddWeek(sam, await GetMealIdsAsync(sam));

        await Assert.That(added.Value.RecipesAdded).IsEqualTo(1);
        await Assert
            .That((await Shop.GetShoppingListAsync(App, sam)).GetFoodIds())
            .IsEquivalentTo(["flour"]);
    }

    [Test]
    public async Task Leftovers_are_skipped_and_the_recipe_goes_on_at_the_scale_of_the_meal_it_was_raised_to()
    {
        var sam = await App.CreateHouseholdAsync();
        var bread = await CreateFlourRecipeAsync(App, sam);
        await App.Plan(sam, bread, GetDay(1));
        await App.PlanLeftovers(sam, await App.GetOnlyMealOnAsync(sam, GetDay(1)), GetDay(3), 2, 1);

        var added = await AddWeek(sam, await GetMealIdsAsync(sam));

        var flour = (await Shop.GetShoppingListAsync(App, sam)).FindItem("flour");
        await Assert.That(added.Value.RecipesAdded).IsEqualTo(1);
        await Assert.That(flour.Item.Contributions.Single().Scale).IsEqualTo(new Rational(2));
        await Assert
            .That(flour.Amount.Parts.Single())
            .IsEqualTo(Quantity.Exact(new Rational(4), Unit.Cup));
    }

    [Test]
    public async Task Naming_only_leftovers_adds_nothing()
    {
        var sam = await App.CreateHouseholdAsync();
        var bread = await CreateFlourRecipeAsync(App, sam);
        await App.Plan(sam, bread, GetDay(1));
        await App.PlanLeftovers(sam, await App.GetOnlyMealOnAsync(sam, GetDay(1)), GetDay(3));
        var leftovers = await App.GetOnlyMealOnAsync(sam, GetDay(3));

        var added = await AddWeek(sam, [leftovers]);

        await Assert.That(added.HasError<NoRecipeMealsToShop>()).IsTrue();
    }

    [Test]
    public async Task Nothing_to_add_is_refused_and_changes_neither_the_list_nor_the_week_nor_the_notices()
    {
        var sam = await App.CreateHouseholdAsync();
        var gone = await App.MakeRecipeWith(
            sam,
            "Gone",
            Shop.CreateLine("2 lemons", 2, null, "lemon")
        );
        await App.Plan(sam, gone, GetDay(0));
        await App.PlanEatingOut(sam, GetDay(1));
        await App.Send<Result>(new DeleteRecipe(sam, gone.Id));
        var ids = await GetMealIdsAsync(sam);
        var noticesBefore = App.Notices.GetNoticesSentTo(sam.HouseholdId).Count;

        var none = await AddWeek(sam, []);
        var onlySkipped = await AddWeek(sam, ids);

        await Assert.That(none.HasError<NoRecipeMealsToShop>()).IsTrue();
        await Assert.That(onlySkipped.HasError<NoRecipeMealsToShop>()).IsTrue();
        await Assert.That((await Shop.GetShoppingListAsync(App, sam)).Version).IsEqualTo(0);
        await Assert
            .That(App.Notices.GetNoticesSentTo(sam.HouseholdId).Count)
            .IsEqualTo(noticesBefore);
        await Assert.That((await App.Read(sam)).AddedToShoppingAt).IsNull();
    }

    [Test]
    public async Task A_meal_the_week_does_not_have_refuses_the_whole_change()
    {
        var sam = await App.CreateHouseholdAsync();
        var bread = await CreateFlourRecipeAsync(App, sam);
        await App.Plan(sam, bread, GetDay(0));
        var real = await GetMealIdsAsync(sam);

        var unknown = await AddWeek(sam, [.. real, Guid.NewGuid()]);
        var otherWeek = await AddWeek(sam, real, NextWeek);
        var notMonday = await AddWeek(sam, real, GetDay(1));

        await Assert.That(unknown.HasError<NoSuchPlannedMeal>()).IsTrue();
        await Assert.That(otherWeek.HasError<NoSuchPlannedMeal>()).IsTrue();
        await Assert.That(notMonday.HasError<WeekInvalid>()).IsTrue();
        await Assert.That((await Shop.GetShoppingListAsync(App, sam)).GetItems()).IsEmpty();
    }

    [Test]
    public async Task Another_household_cannot_add_our_week_and_our_list_is_unchanged()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        var bread = await CreateFlourRecipeAsync(App, sam);
        await App.Plan(sam, bread, GetDay(0));
        var ids = await GetMealIdsAsync(sam);

        var theirs = await AddWeek(alex, ids);

        await Assert.That(theirs.HasError<NoSuchPlannedMeal>()).IsTrue();
        await Assert.That((await Shop.GetShoppingListAsync(App, alex)).GetItems()).IsEmpty();
        await Assert.That((await Shop.GetShoppingListAsync(App, sam)).GetItems()).IsEmpty();
        await Assert.That((await App.Read(sam)).AddedToShoppingAt).IsNull();
    }

    [Test]
    public async Task The_week_remembers_when_it_was_added_and_can_be_added_again()
    {
        var sam = await App.CreateHouseholdAsync();
        var bread = await CreateFlourRecipeAsync(App, sam);
        await App.Plan(sam, bread, GetDay(0));
        var ids = await GetMealIdsAsync(sam);
        var first = new DateTimeOffset(2026, 12, 8, 10, 0, 0, TimeSpan.Zero);
        App.Clock.Set(first);

        var added = await AddWeek(sam, ids);
        App.Clock.Advance(TimeSpan.FromHours(3));
        var again = await AddWeek(sam, ids);

        await Assert.That(added.Value.Week.AddedToShoppingAt).IsEqualTo(first);
        await Assert.That(again.Value.ReplacedRecipeIds).IsEquivalentTo([bread.Id]);
        await Assert.That((await App.Read(sam)).AddedToShoppingAt).IsEqualTo(first.AddHours(3));
        await Assert.That((await App.Read(sam, NextWeek)).AddedToShoppingAt).IsNull();
    }

    [Test]
    public async Task With_the_pantry_left_out_the_list_lacks_the_foods_on_hand_and_the_answer_names_them()
    {
        var sam = await App.CreateHouseholdAsync();
        var risotto = await App.MakeRecipeWith(
            sam,
            "Risotto",
            Shop.CreateLine("1 cup rice", 1, "cup", "rice"),
            Shop.CreateLine("2 leeks", 2, null, "leek")
        );
        await App.Plan(sam, risotto, GetDay(1));
        var cupboard = (await App.AddLocation(sam, "Cupboard")).Value.Locations.Single();
        await App.Stock(sam, cupboard.Id, "rice");

        var added = await AddWeek(sam, await GetMealIdsAsync(sam), leaveOutPantry: true);

        await Assert
            .That((await Shop.GetShoppingListAsync(App, sam)).GetFoodIds())
            .IsEquivalentTo(["leek"]);
        await Assert.That(added.Value.RecipesAdded).IsEqualTo(1);
        await Assert.That(added.Value.LeftOut).IsEquivalentTo([new LeftOutFood("Rice", false)]);
    }

    [Test]
    public async Task Without_the_pantry_left_out_every_line_goes_on_and_nothing_is_named()
    {
        var sam = await App.CreateHouseholdAsync();
        var risotto = await App.MakeRecipeWith(
            sam,
            "Risotto",
            Shop.CreateLine("1 cup rice", 1, "cup", "rice"),
            Shop.CreateLine("2 leeks", 2, null, "leek")
        );
        await App.Plan(sam, risotto, GetDay(1));
        var cupboard = (await App.AddLocation(sam, "Cupboard")).Value.Locations.Single();
        await App.Stock(sam, cupboard.Id, "rice");

        var added = await AddWeek(sam, await GetMealIdsAsync(sam));

        await Assert
            .That((await Shop.GetShoppingListAsync(App, sam)).GetFoodIds())
            .IsEquivalentTo(["leek", "rice"]);
        await Assert.That(added.Value.LeftOut).IsEmpty();
    }

    [Test]
    public async Task A_recipe_already_on_the_list_has_its_share_replaced_by_the_lines_the_pantry_does_not_cover()
    {
        var sam = await App.CreateHouseholdAsync();
        var risotto = await App.MakeRecipeWith(
            sam,
            "Risotto",
            Shop.CreateLine("1 cup rice", 1, "cup", "rice"),
            Shop.CreateLine("2 leeks", 2, null, "leek")
        );
        await Shop.AddRecipe(App, sam, risotto);
        await App.Plan(sam, risotto, GetDay(1));
        var cupboard = (await App.AddLocation(sam, "Cupboard")).Value.Locations.Single();
        await App.Stock(sam, cupboard.Id, "rice");

        var added = await AddWeek(sam, await GetMealIdsAsync(sam), leaveOutPantry: true);

        await Assert.That(added.Value.ReplacedRecipeIds).IsEquivalentTo([risotto.Id]);
        await Assert
            .That((await Shop.GetShoppingListAsync(App, sam)).GetFoodIds())
            .IsEquivalentTo(["leek"]);
    }

    [Test]
    public async Task A_planned_recipes_linked_recipe_puts_its_ingredients_on_the_list()
    {
        var sam = await App.CreateHouseholdAsync();
        var pizza = await Shop.MakePizzaOn(App, sam, await Shop.MakeDough(App, sam));
        await App.Plan(sam, pizza, GetDay(1));

        var added = await AddWeek(sam, await GetMealIdsAsync(sam));

        var list = await Shop.GetShoppingListAsync(App, sam);
        await Assert.That(added.IsSuccess).IsTrue();
        await Assert.That(list.GetFoodIds()).IsEquivalentTo(["flour"]);
        await Assert
            .That(list.FindItem("flour").GetRecipeTitles())
            .IsEquivalentTo(["Pizza Margherita"]);
    }

    [Test]
    public async Task A_linked_recipes_line_the_pantry_covers_stays_off_the_list_and_is_named()
    {
        var sam = await App.CreateHouseholdAsync();
        var dough = (
            await App.Send<Result<Recipe>>(
                new CreateRecipe(
                    sam,
                    "Pizza dough",
                    [
                        new IngredientGroupInput(
                            null,
                            [
                                Shop.CreateLine("500 g flour", 500, "g", "flour"),
                                Shop.CreateLine("1 cup milk", 1, "cup", "milk"),
                            ]
                        ),
                    ],
                    [],
                    Facts: new RecipeFactsInput(new YieldInput(4, 1, null, null, "cups"))
                )
            )
        ).Value;
        var pizza = await Shop.MakePizzaOn(App, sam, dough);
        await App.Plan(sam, pizza, GetDay(1));
        var cupboard = (await App.AddLocation(sam, "Cupboard")).Value.Locations.Single();
        await App.Stock(sam, cupboard.Id, "flour");

        var added = await AddWeek(sam, await GetMealIdsAsync(sam), leaveOutPantry: true);

        await Assert
            .That((await Shop.GetShoppingListAsync(App, sam)).GetFoodIds())
            .IsEquivalentTo(["milk"]);
        await Assert.That(added.Value.LeftOut).IsEquivalentTo([new LeftOutFood("Flour", false)]);
    }

    [Test]
    public async Task A_line_left_out_by_id_stays_off_the_list_and_an_id_of_no_line_is_ignored()
    {
        var sam = await App.CreateHouseholdAsync();
        var risotto = await App.MakeRecipeWith(
            sam,
            "Risotto",
            Shop.CreateLine("1 cup rice", 1, "cup", "rice"),
            Shop.CreateLine("2 leeks", 2, null, "leek")
        );
        await App.Plan(sam, risotto, GetDay(1));
        var rice = risotto.IngredientGroups[0].Lines[0].Id;

        var added = await AddWeek(sam, await GetMealIdsAsync(sam), leftOut: [rice, Guid.NewGuid()]);

        await Assert.That(added.Value.LeftOut).IsEmpty();
        await Assert
            .That((await Shop.GetShoppingListAsync(App, sam)).GetFoodIds())
            .IsEquivalentTo(["leek"]);
    }

    [Test]
    public async Task A_linked_recipes_line_left_out_by_id_stays_off_the_list()
    {
        var sam = await App.CreateHouseholdAsync();
        var dough = await Shop.MakeDough(App, sam);
        var pizza = await Shop.MakePizzaOn(App, sam, dough);
        await App.Plan(sam, pizza, GetDay(1));

        await AddWeek(
            sam,
            await GetMealIdsAsync(sam),
            leftOut: [dough.IngredientGroups[0].Lines[0].Id]
        );

        await Assert.That((await Shop.GetShoppingListAsync(App, sam)).GetItems()).IsEmpty();
    }

    [Test]
    public async Task Adding_marks_the_named_recipe_meals_shopped_and_no_other_meal()
    {
        var sam = await App.CreateHouseholdAsync();
        var bread = await CreateFlourRecipeAsync(App, sam);
        var soup = await App.MakeRecipeWith(
            sam,
            "Soup",
            Shop.CreateLine("2 lemons", 2, null, "lemon")
        );
        await App.Plan(sam, bread, GetDay(1), 2, 1);
        await App.Plan(sam, soup, GetDay(2));
        await App.PlanEatingOut(sam, GetDay(3));
        var named = await App.GetOnlyMealOnAsync(sam, GetDay(1));
        var eatingOut = await App.GetOnlyMealOnAsync(sam, GetDay(3));

        var added = await AddWeek(sam, [named, eatingOut]);

        await Assert
            .That(added.Value.Week.Meals.Where(m => m.Shopped).Select(m => m.Meal.Id))
            .IsEquivalentTo([named]);
        await Assert
            .That((await App.Read(sam)).Meals.Where(m => m.Shopped).Select(m => m.Meal.Id))
            .IsEquivalentTo([named]);
    }
}
