using FluentResults;
using KungFood.Application.Menus;
using KungFood.Application.Recipes;
using KungFood.Domain.Menus;
using KungFood.Integration.Tests.Planning;
using KungFood.Integration.Tests.UseCases;
using KungFood.Kitchen;
using TUnit.Assertions.Enums;
using static KungFood.Integration.Tests.Menus.MenuScenes;
using static KungFood.Integration.Tests.Planning.PlanningScenes;

namespace KungFood.Integration.Tests.Menus;

public class MakingMenusOnPostgres
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task A_menu_is_kept_with_no_dishes_and_a_timeline_of_only_serve()
    {
        var sam = await App.CreateHouseholdAsync();

        var made = await App.Make(sam, "  Christmas dinner ");

        var read = await App.Read(sam, made.Value);
        await Assert.That(made.IsSuccess).IsTrue();
        await Assert.That(read.Menu.Name).IsEqualTo("Christmas dinner");
        await Assert.That(read.Menu.Date).IsEqualTo(Christmas);
        await Assert.That(read.Menu.ServeTime).IsEqualTo(Five);
        await Assert.That(read.Dishes).IsEmpty();
        await Assert.That(DescribeTimeline(read)).IsEquivalentTo(["17:00 Serve"]);
    }

    [Test]
    public async Task Menus_are_listed_by_date_then_time_each_with_its_dishes_and_first_start()
    {
        var sam = await App.CreateHouseholdAsync();
        var soup = await App.CreateRecipeAsync(sam, "Soup");
        var turkey = await App.CreateTimedRecipeAsync(sam, "Roast turkey", 270);
        var late = (await App.Make(sam, "Late", Christmas, new TimeOnly(19, 0))).Value;
        var early = (await App.Make(sam, "Early", Christmas, new TimeOnly(12, 0))).Value;
        await App.Make(sam, "Before", Christmas.AddDays(-1), new TimeOnly(23, 0));
        await App.Put(sam, early, soup);
        await App.Put(sam, late, turkey);
        await App.Put(sam, late, soup);
        await App.Send<Result>(new DeleteRecipe(sam, soup.Id));

        var listed = await App.Send<IReadOnlyList<MenuView>>(new ListMenus(sam));

        await Assert
            .That(listed.Select(m => m.Menu.Name))
            .IsEquivalentTo(["Before", "Early", "Late"], CollectionOrdering.Matching);
        await Assert
            .That(
                listed.Select(m =>
                    string.Join(",", m.Dishes.Select(d => $"{d.Title} {d.RecipeGone}"))
                )
            )
            .IsEquivalentTo(
                ["", "Soup True", "Roast turkey False,Soup True"],
                CollectionOrdering.Matching
            );
        await Assert
            .That(listed.Select(m => m.Timeline.FirstStartAt))
            .IsEquivalentTo(
                [null, null, (DateTime?)new DateTime(2026, 12, 25, 14, 30, 0)],
                CollectionOrdering.Matching
            );
    }

    [Test]
    public async Task People_are_kept_changed_and_cleared_and_change_the_dishes_that_served_everyone()
    {
        var sam = await App.CreateHouseholdAsync();
        var forEight = (await App.CreateServingRecipeAsync(sam, "Stew", 4)).Value;
        var forFour = (await App.CreateServingRecipeAsync(sam, "Salad", 4)).Value;
        var made = (await App.Make(sam, people: 8)).Value;
        await App.Put(sam, made, forEight);
        await App.Put(sam, made, forFour, 1, 1);

        var changed = await App.Send<Result<MenuView>>(
            new UpdateMenu(sam, made.Menu.Id, "Christmas dinner", Christmas, Five, 10)
        );
        var read = await App.Read(sam, made);
        await App.Send<Result<MenuView>>(
            new UpdateMenu(sam, made.Menu.Id, "Christmas dinner", Christmas, Five)
        );
        var cleared = await App.Read(sam, made);

        await Assert.That(made.Menu.People).IsEqualTo(8);
        await Assert.That(changed.Value.Menu.People).IsEqualTo(10);
        await Assert.That(read.Menu.People).IsEqualTo(10);
        await Assert
            .That(read.Dishes.Select(d => d.Dish.Scale))
            .IsEquivalentTo([new Rational(5, 2), Rational.One], CollectionOrdering.Matching);
        await Assert.That(cleared.Menu.People).IsNull();
    }

    [Test]
    public async Task A_dish_added_with_no_scale_serves_the_menus_people_at_the_position_asked_for()
    {
        var sam = await App.CreateHouseholdAsync();
        var stew = (await App.CreateServingRecipeAsync(sam, "Stew", 3)).Value;
        var bread = await App.CreateRecipeAsync(sam, "Bread");
        var menu = (await App.Make(sam, people: 8)).Value;
        await App.Put(sam, menu, bread);

        await App.Send<Result<MenuView>>(
            new AddMenuDish(sam, menu.Menu.Id, stew.Id, null, null, Position: 0)
        );

        var dishes = (await App.Read(sam, menu)).Dishes;
        await Assert
            .That(dishes.Select(d => d.Dish.Title))
            .IsEquivalentTo(["Stew", "Bread"], CollectionOrdering.Matching);
        await Assert.That(dishes[0].Dish.Scale).IsEqualTo(new Rational(8, 3));
        await Assert.That(dishes[0].Yield!.Amount).IsEqualTo(new Rational(3, 1));
    }

    [Test]
    public async Task People_out_of_bounds_are_refused_and_nothing_changes()
    {
        var sam = await App.CreateHouseholdAsync();
        var menu = (await App.Make(sam, people: 4)).Value;

        var made = await App.Make(sam, "Nobody", people: 0);
        var changed = await App.Send<Result<MenuView>>(
            new UpdateMenu(sam, menu.Menu.Id, "Crowd", Christmas, Five, 101)
        );

        var read = await App.Read(sam, menu);
        await Assert.That(made.HasError<MenuPeopleInvalid>()).IsTrue();
        await Assert.That(changed.HasError<MenuPeopleInvalid>()).IsTrue();
        await Assert.That(read.Menu.Name).IsEqualTo("Christmas dinner");
        await Assert.That(read.Menu.People).IsEqualTo(4);
        await Assert
            .That((await App.Send<IReadOnlyList<MenuView>>(new ListMenus(sam))).Count)
            .IsEqualTo(1);
    }

    [Test]
    public async Task Changing_a_menu_keeps_its_dishes_and_deleting_it_keeps_the_recipes()
    {
        var sam = await App.CreateHouseholdAsync();
        var soup = await App.CreateRecipeAsync(sam, "Soup");
        var menu = (await App.Make(sam)).Value;
        await App.Put(sam, menu, soup);

        var changed = await App.Send<Result<MenuView>>(
            new UpdateMenu(
                sam,
                menu.Menu.Id,
                "Boxing day",
                Christmas.AddDays(1),
                new TimeOnly(9, 30)
            )
        );
        var deleted = await App.Send<Result>(new DeleteMenu(sam, menu.Menu.Id));

        await Assert.That(changed.Value.Menu.Name).IsEqualTo("Boxing day");
        await Assert.That(changed.Value.Menu.Date).IsEqualTo(Christmas.AddDays(1));
        await Assert.That(changed.Value.Dishes.Single().Title).IsEqualTo("Soup");
        await Assert.That(deleted.IsSuccess).IsTrue();
        await Assert
            .That(
                (
                    await App.Send<Result<MenuView>>(new GetMenu(sam, menu.Menu.Id))
                ).HasError<NoSuchMenu>()
            )
            .IsTrue();
        await Assert.That((await App.Send<IReadOnlyList<MenuView>>(new ListMenus(sam)))).IsEmpty();
        await Assert
            .That(
                (
                    await App.Send<Result<Domain.Recipes.Recipe>>(new GetRecipe(sam, soup.Id))
                ).IsSuccess
            )
            .IsTrue();
    }

    [Test]
    public async Task A_dish_copies_the_title_goes_last_and_keeps_an_exact_scale()
    {
        var sam = await App.CreateHouseholdAsync();
        var soup = await App.CreateRecipeAsync(sam, "Soup");
        var bread = await App.CreateRecipeAsync(sam, "Bread");
        var menu = (await App.Make(sam)).Value;

        await App.Put(sam, menu, soup, 3, 2);
        var added = await App.Put(sam, menu, bread);

        var dishes = (await App.Read(sam, menu)).Dishes;
        await Assert.That(added.IsSuccess).IsTrue();
        await Assert
            .That(dishes.Select(d => d.Dish.RecipeId))
            .IsEquivalentTo([soup.Id, bread.Id], CollectionOrdering.Matching);
        await Assert.That(dishes[0].Dish.Title).IsEqualTo("Soup");
        await Assert.That(dishes[0].Dish.Scale).IsEqualTo(new Rational(3, 2));
        await Assert.That(dishes[1].Dish.Scale).IsEqualTo(Rational.One);
    }

    [Test]
    public async Task A_dishs_scale_changes_and_a_dish_comes_off()
    {
        var sam = await App.CreateHouseholdAsync();
        var turkey = await App.CreateTimedRecipeAsync(sam, "Roast turkey", 270);
        var menu = (await App.Put(sam, (await App.Make(sam)).Value, turkey)).Value;
        var dish = menu.Dishes.Single().Dish;

        var doubled = await App.Send<Result<MenuView>>(
            new UpdateMenuDish(sam, menu.Menu.Id, dish.Id, 2, 1)
        );
        var removed = await App.Send<Result<MenuView>>(
            new RemoveMenuDish(sam, menu.Menu.Id, dish.Id)
        );

        await Assert.That(doubled.Value.Dishes.Single().Dish.Scale).IsEqualTo(new Rational(2, 1));
        await Assert.That(removed.Value.Dishes).IsEmpty();
    }

    [Test]
    public async Task A_recipes_changed_times_show_on_the_next_read()
    {
        var sam = await App.CreateHouseholdAsync();
        var turkey = await App.CreateTimedRecipeAsync(sam, "Roast turkey", 270);
        var menu = (await App.Put(sam, (await App.Make(sam)).Value, turkey)).Value;

        await App.Send<Result<Domain.Recipes.Recipe>>(
            new UpdateRecipe(
                sam,
                turkey.Id,
                turkey.Version,
                "Roast turkey",
                [],
                [],
                new RecipeFactsInput(TotalMinutes: 300)
            )
        );

        await Assert
            .That(DescribeTimeline(await App.Read(sam, menu)))
            .IsEquivalentTo(
                ["12:00 Start Roast turkey", "17:00 Serve"],
                CollectionOrdering.Matching
            );
    }

    [Test]
    public async Task A_dish_whose_recipe_is_deleted_reads_as_gone_without_times_and_can_be_removed()
    {
        var sam = await App.CreateHouseholdAsync();
        var turkey = await App.CreateTimedRecipeAsync(sam, "Roast turkey", 270);
        var menu = (await App.Put(sam, (await App.Make(sam)).Value, turkey)).Value;
        await App.Send<Result>(new DeleteRecipe(sam, turkey.Id));

        var read = await App.Read(sam, menu);
        var removed = await App.Send<Result<MenuView>>(
            new RemoveMenuDish(sam, menu.Menu.Id, read.Dishes.Single().Dish.Id)
        );

        await Assert.That(read.Dishes.Single().RecipeGone).IsTrue();
        await Assert.That(read.Dishes.Single().Title).IsEqualTo("Roast turkey");
        await Assert.That(DescribeTimeline(read)).IsEquivalentTo(["17:00 Serve"]);
        await Assert.That(read.Timeline.UntimedDishIds).IsEmpty();
        await Assert.That(removed.Value.Dishes).IsEmpty();
    }

    [Test]
    public async Task A_refused_change_leaves_the_menu_as_it_was()
    {
        var sam = await App.CreateHouseholdAsync();
        var soup = await App.CreateRecipeAsync(sam, "Soup");
        var menu = (await App.Put(sam, (await App.Make(sam)).Value, soup)).Value;

        var again = await App.Put(sam, menu, soup, 2, 1);
        var badScale = await App.Put(sam, menu, await App.CreateRecipeAsync(sam, "Bread"), 0, 1);
        var badName = await App.Send<Result<MenuView>>(
            new UpdateMenu(sam, menu.Menu.Id, " ", Christmas, Five)
        );

        var read = await App.Read(sam, menu);
        await Assert.That(again.HasError<RecipeAlreadyOnMenu>()).IsTrue();
        await Assert.That(badScale.HasError<DishScaleInvalid>()).IsTrue();
        await Assert.That(badName.HasError<MenuNameInvalid>()).IsTrue();
        await Assert.That(read.Dishes.Single().Dish.Scale).IsEqualTo(Rational.One);
        await Assert.That(read.Menu.Name).IsEqualTo("Christmas dinner");
    }

    [Test]
    public async Task A_household_has_at_most_100_menus()
    {
        var sam = await App.CreateHouseholdAsync();
        for (var i = 0; i < MenuRules.MaxMenus; i++)
            await App.Make(sam, $"Menu {i}");

        var over = await App.Make(sam, "One too many");

        await Assert.That(over.HasError<TooManyMenus>()).IsTrue();
        await Assert
            .That((await App.Send<IReadOnlyList<MenuView>>(new ListMenus(sam))).Count)
            .IsEqualTo(MenuRules.MaxMenus);
    }

    [Test]
    public async Task Another_households_menu_and_recipe_read_as_absent_and_nothing_changes()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        var theirs = await App.CreateRecipeAsync(alex, "Stew");
        var menu = (await App.Make(sam)).Value;

        var read = await App.Send<Result<MenuView>>(new GetMenu(alex, menu.Menu.Id));
        var changed = await App.Send<Result<MenuView>>(
            new UpdateMenu(alex, menu.Menu.Id, "Mine now", Christmas, Five)
        );
        var added = await App.Put(alex, menu, theirs);
        var removed = await App.Send<Result>(new DeleteMenu(alex, menu.Menu.Id));
        var theirRecipe = await App.Put(sam, menu, theirs);
        var theirList = await App.Send<IReadOnlyList<MenuView>>(new ListMenus(alex));
        var noDish = await App.Send<Result<MenuView>>(
            new RemoveMenuDish(sam, menu.Menu.Id, Guid.NewGuid())
        );

        await Assert.That(read.HasError<NoSuchMenu>()).IsTrue();
        await Assert.That(changed.HasError<NoSuchMenu>()).IsTrue();
        await Assert.That(added.HasError<NoSuchMenu>()).IsTrue();
        await Assert.That(removed.HasError<NoSuchMenu>()).IsTrue();
        await Assert.That(theirRecipe.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(noDish.HasError<NoSuchDish>()).IsTrue();
        await Assert.That(theirList).IsEmpty();
        await Assert.That((await App.Read(sam, menu)).Menu.Name).IsEqualTo("Christmas dinner");
    }
}
