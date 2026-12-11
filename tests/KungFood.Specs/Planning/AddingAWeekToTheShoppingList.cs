using FluentResults;
using KungFood.Application.Planning;
using KungFood.Application.Recipes;
using KungFood.Application.Shopping;
using KungFood.Domain.Live;
using KungFood.Domain.Planning;
using KungFood.Domain.Shopping;
using KungFood.Kitchen;
using KungFood.Specs.Eaters;
using KungFood.Specs.Imports;
using KungFood.Testing;
using static KungFood.Specs.Planning.PlanningScenes;
using Shop = KungFood.Specs.Shopping.ShoppingScenes;

namespace KungFood.Specs.Planning;

public class AddingAWeekToTheShoppingList
{
    private static async Task<(SpecSystem System, SignedUpAccount Sam)> StartAsync()
    {
        var system = await ImportsSystem.StartAsync();
        return (system, await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam"));
    }

    private static Task<Result<WeekAddedToShoppingList>> AddWeek(
        SpecSystem system,
        SignedUpAccount who,
        IEnumerable<Guid> mealIds,
        DateOnly? week = null
    ) =>
        system.Send<Result<WeekAddedToShoppingList>>(
            new AddWeekToShoppingList(who.Caller, week ?? Week, [.. mealIds])
        );

    private static async Task<Guid[]> MealIds(SpecSystem system, SignedUpAccount who) =>
        [.. (await Read(system, who)).Meals.Select(m => m.Meal.Id)];

    private static IReadOnlyList<HouseholdNotice> Sent(SpecSystem system) =>
        system.Fake<InMemoryHouseholdNotices>().Sent;

    [Test]
    public async Task Two_recipes_land_on_the_list_each_item_naming_its_recipe_in_one_version_step_and_one_notice()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var soup = await Shop.MakeRecipe(
            system,
            sam,
            "Soup",
            Shop.Line("2 lemons", 2, null, "lemon")
        );
        var bread = await Shop.MakeRecipe(
            system,
            sam,
            "Bread",
            Shop.Line("200 g flour", 200, "g", "flour")
        );
        await PlanRecipe(system, sam, soup, Day(1));
        await PlanRecipe(system, sam, bread, Day(3));
        await Shop.AddByHand(system, sam, "oat milk");
        var before = await Shop.Listed(system, sam);
        var noticesBefore = Sent(system).Count;

        var added = await AddWeek(system, sam, await MealIds(system, sam));

        var list = await Shop.Listed(system, sam);
        await Assert.That(added.IsSuccess).IsTrue();
        await Assert.That(added.Value.RecipesAdded).IsEqualTo(2);
        await Assert.That(added.Value.ReplacedRecipeIds).IsEmpty();
        await Assert.That(list.Version).IsEqualTo(before.Version + 1);
        await Assert.That(added.Value.ShoppingListVersion).IsEqualTo(list.Version);
        await Assert.That(Shop.RecipeTitles(Shop.ItemFor(list, "lemon"))).IsEquivalentTo(["Soup"]);
        await Assert.That(Shop.RecipeTitles(Shop.ItemFor(list, "flour"))).IsEquivalentTo(["Bread"]);
        await Assert
            .That(Sent(system).Skip(noticesBefore))
            .IsEquivalentTo([
                new HouseholdNotice(sam.Caller.HouseholdId, LiveEntity.ShoppingList, list.Version),
            ]);
    }

    [Test]
    public async Task A_recipe_planned_twice_goes_on_once_at_the_exact_sum_of_its_scales()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var bread = await Shop.MakeRecipe(
            system,
            sam,
            "Bread",
            Shop.Line("1 1/2 cups flour", 3, "cup", "flour", 2)
        );
        await PlanRecipe(system, sam, bread, Day(1));
        await PlanRecipe(system, sam, bread, Day(4), 2, 1);

        var added = await AddWeek(system, sam, await MealIds(system, sam));

        var flour = Shop.ItemFor(await Shop.Listed(system, sam), "flour");
        await Assert.That(added.Value.RecipesAdded).IsEqualTo(1);
        var share = flour.Item.Contributions.Single();
        await Assert.That(share.Scale).IsEqualTo(new Rational(3));
        await Assert
            .That(flour.Amount.Parts.Single())
            .IsEqualTo(Quantity.Exact(new Rational(9, 2), Unit.Cup));
    }

    [Test]
    public async Task Two_recipes_that_need_the_same_food_make_one_item_with_both_shares()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var bread = await Shop.MakeRecipe(
            system,
            sam,
            "Bread",
            Shop.Line("2 cups flour", 2, "cup", "flour")
        );
        var cake = await Shop.MakeRecipe(
            system,
            sam,
            "Cake",
            Shop.Line("1 cup flour", 1, "cup", "flour")
        );
        await PlanRecipe(system, sam, bread, Day(0));
        await PlanRecipe(system, sam, cake, Day(2));

        await AddWeek(system, sam, await MealIds(system, sam));

        var list = await Shop.Listed(system, sam);
        var flour = Shop.ItemFor(list, "flour");
        await Assert.That(Shop.Items(list).Count).IsEqualTo(1);
        await Assert.That(Shop.RecipeTitles(flour)).IsEquivalentTo(["Bread", "Cake"]);
        await Assert
            .That(flour.Amount.Parts.Single())
            .IsEqualTo(Quantity.Exact(new Rational(3), Unit.Cup));
    }

    [Test]
    public async Task Only_the_ticked_meals_go_on()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var soup = await Shop.MakeRecipe(
            system,
            sam,
            "Soup",
            Shop.Line("2 lemons", 2, null, "lemon")
        );
        var bread = await Shop.MakeRecipe(
            system,
            sam,
            "Bread",
            Shop.Line("200 g flour", 200, "g", "flour")
        );
        await PlanRecipe(system, sam, soup, Day(0));
        await PlanRecipe(system, sam, bread, Day(3));
        var past = MealOn(await Read(system, sam), Day(0), 0).Meal;
        var future = MealOn(await Read(system, sam), Day(3), 0).Meal;

        var added = await AddWeek(system, sam, [future.Id]);

        var list = await Shop.Listed(system, sam);
        await Assert.That(added.Value.RecipesAdded).IsEqualTo(1);
        await Assert.That(Shop.FoodIds(list)).IsEquivalentTo(["flour"]);
        await Assert.That(past.Id).IsNotEqualTo(future.Id);
    }

    [Test]
    public async Task A_recipe_already_on_the_list_has_its_share_replaced_not_added_to_and_is_named_in_the_answer()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var bread = await Shop.MakeRecipe(
            system,
            sam,
            "Bread",
            Shop.Line("2 cups flour", 2, "cup", "flour")
        );
        await Shop.AddRecipe(system, sam, bread);
        await PlanRecipe(system, sam, bread, Day(2), 2, 1);

        var added = await AddWeek(system, sam, await MealIds(system, sam));

        var flour = Shop.ItemFor(await Shop.Listed(system, sam), "flour");
        await Assert.That(added.Value.ReplacedRecipeIds).IsEquivalentTo([bread.Id]);
        await Assert.That(flour.Item.Contributions.Count).IsEqualTo(1);
        await Assert
            .That(flour.Amount.Parts.Single())
            .IsEqualTo(Quantity.Exact(new Rational(4), Unit.Cup));
    }

    [Test]
    public async Task Eating_out_and_a_deleted_recipe_are_skipped_and_the_answer_counts_only_what_went_on()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var bread = await Shop.MakeRecipe(
            system,
            sam,
            "Bread",
            Shop.Line("2 cups flour", 2, "cup", "flour")
        );
        var gone = await Shop.MakeRecipe(
            system,
            sam,
            "Gone",
            Shop.Line("2 lemons", 2, null, "lemon")
        );
        await PlanRecipe(system, sam, bread, Day(0));
        await PlanRecipe(system, sam, gone, Day(1));
        await PlanEatingOut(system, sam, Day(2));
        await system.Send<Result>(new DeleteRecipe(sam.Caller, gone.Id));

        var added = await AddWeek(system, sam, await MealIds(system, sam));

        await Assert.That(added.Value.RecipesAdded).IsEqualTo(1);
        await Assert.That(Shop.FoodIds(await Shop.Listed(system, sam))).IsEquivalentTo(["flour"]);
    }

    [Test]
    public async Task Leftovers_are_skipped_and_the_recipe_goes_on_at_the_scale_of_the_meal_it_was_raised_to()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var bread = await Shop.MakeRecipe(
            system,
            sam,
            "Bread",
            Shop.Line("2 cups flour", 2, "cup", "flour")
        );
        await PlanRecipe(system, sam, bread, Day(1));
        await PlanLeftovers(
            system,
            sam,
            MealOn(await Read(system, sam), Day(1), 0).Meal.Id,
            Day(3),
            2,
            1
        );

        var added = await AddWeek(system, sam, await MealIds(system, sam));

        var flour = Shop.ItemFor(await Shop.Listed(system, sam), "flour");
        await Assert.That(added.Value.RecipesAdded).IsEqualTo(1);
        await Assert.That(flour.Item.Contributions.Single().Scale).IsEqualTo(new Rational(2));
        await Assert
            .That(flour.Amount.Parts.Single())
            .IsEqualTo(Quantity.Exact(new Rational(4), Unit.Cup));
    }

    [Test]
    public async Task Naming_only_leftovers_adds_nothing()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var bread = await Shop.MakeRecipe(
            system,
            sam,
            "Bread",
            Shop.Line("2 cups flour", 2, "cup", "flour")
        );
        await PlanRecipe(system, sam, bread, Day(1));
        await PlanLeftovers(
            system,
            sam,
            MealOn(await Read(system, sam), Day(1), 0).Meal.Id,
            Day(3)
        );
        var leftovers = MealOn(await Read(system, sam), Day(3), 0).Meal.Id;

        var added = await AddWeek(system, sam, [leftovers]);

        await Assert.That(added.HasError<NoRecipeMealsToShop>()).IsTrue();
    }

    [Test]
    public async Task Nothing_to_add_is_refused_and_changes_neither_the_list_nor_the_week()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var gone = await Shop.MakeRecipe(
            system,
            sam,
            "Gone",
            Shop.Line("2 lemons", 2, null, "lemon")
        );
        await PlanRecipe(system, sam, gone, Day(0));
        await PlanEatingOut(system, sam, Day(1));
        await system.Send<Result>(new DeleteRecipe(sam.Caller, gone.Id));
        var ids = await MealIds(system, sam);
        var noticesBefore = Sent(system).Count;

        var none = await AddWeek(system, sam, []);
        var onlySkipped = await AddWeek(system, sam, ids);

        await Assert.That(none.HasError<NoRecipeMealsToShop>()).IsTrue();
        await Assert.That(onlySkipped.HasError<NoRecipeMealsToShop>()).IsTrue();
        await Assert.That((await Shop.Listed(system, sam)).Version).IsEqualTo(0);
        await Assert.That(Sent(system).Count).IsEqualTo(noticesBefore);
        await Assert.That((await Read(system, sam)).AddedToShoppingAt).IsNull();
    }

    [Test]
    public async Task A_meal_the_week_does_not_have_refuses_the_whole_change()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var bread = await Shop.MakeRecipe(
            system,
            sam,
            "Bread",
            Shop.Line("2 cups flour", 2, "cup", "flour")
        );
        await PlanRecipe(system, sam, bread, Day(0));
        var real = await MealIds(system, sam);

        var unknown = await AddWeek(system, sam, [.. real, Guid.NewGuid()]);
        var otherWeek = await AddWeek(system, sam, real, NextWeek);
        var notMonday = await AddWeek(system, sam, real, Day(1));

        await Assert.That(unknown.HasError<NoSuchPlannedMeal>()).IsTrue();
        await Assert.That(otherWeek.HasError<NoSuchPlannedMeal>()).IsTrue();
        await Assert.That(notMonday.HasError<WeekInvalid>()).IsTrue();
        await Assert.That(Shop.Items(await Shop.Listed(system, sam))).IsEmpty();
    }

    [Test]
    public async Task Another_household_cannot_add_our_week_and_our_list_is_unchanged()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");
        var bread = await Shop.MakeRecipe(
            system,
            sam,
            "Bread",
            Shop.Line("2 cups flour", 2, "cup", "flour")
        );
        await PlanRecipe(system, sam, bread, Day(0));
        var ids = await MealIds(system, sam);

        var theirs = await AddWeek(system, alex, ids);

        await Assert.That(theirs.HasError<NoSuchPlannedMeal>()).IsTrue();
        await Assert.That(Shop.Items(await Shop.Listed(system, alex))).IsEmpty();
        await Assert.That(Shop.Items(await Shop.Listed(system, sam))).IsEmpty();
        await Assert.That((await Read(system, sam)).AddedToShoppingAt).IsNull();
    }

    [Test]
    public async Task The_week_remembers_when_it_was_added_and_can_be_added_again()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var bread = await Shop.MakeRecipe(
            system,
            sam,
            "Bread",
            Shop.Line("2 cups flour", 2, "cup", "flour")
        );
        await PlanRecipe(system, sam, bread, Day(0));
        var ids = await MealIds(system, sam);
        var clock = system.Fake<FakeClock>();
        var first = clock.GetUtcNow();

        var added = await AddWeek(system, sam, ids);
        clock.Advance(TimeSpan.FromHours(3));
        var again = await AddWeek(system, sam, ids);

        await Assert.That(added.Value.Week.AddedToShoppingAt).IsEqualTo(first);
        await Assert.That(again.Value.ReplacedRecipeIds).IsEquivalentTo([bread.Id]);
        await Assert.That((await Read(system, sam)).AddedToShoppingAt).IsEqualTo(first.AddHours(3));
        await Assert.That((await Read(system, sam, NextWeek)).AddedToShoppingAt).IsNull();
    }
}
