using KungFood.Domain.Menus;
using KungFood.Domain.Recipes;
using KungFood.Kitchen;
using TUnit.Assertions.Enums;
using static KungFood.Specs.Rules.Menus.MenuExamples;

namespace KungFood.Specs.Rules.Menus;

public class MakingAndChangingMenus
{
    [Test]
    public async Task A_name_is_trimmed_and_kept_from_1_to_80_characters()
    {
        await Assert.That(MenuRules.CleanName("  Christmas dinner ")).IsEqualTo("Christmas dinner");
        await Assert.That(MenuRules.CleanName(new string('a', 80))).IsNotNull();
        await Assert.That(MenuRules.CleanName(new string('a', 81))).IsNull();
        await Assert.That(MenuRules.CleanName("   ")).IsNull();
        await Assert.That(MenuRules.CleanName(null)).IsNull();
    }

    [Test]
    public async Task A_serving_time_is_kept_to_the_minute()
    {
        var menu = MenuRules.Create(Guid.NewGuid(), "Lunch", Christmas, new TimeOnly(12, 30, 45));

        await Assert.That(menu.ServeTime).IsEqualTo(new TimeOnly(12, 30));
        await Assert.That(menu.Dishes).IsEmpty();
    }

    [Test]
    public async Task Changing_a_menu_keeps_its_dishes()
    {
        var menu = CreateDinnerMenu(CreateDish("Soup"));

        var changed = MenuRules.Change(
            menu,
            "Boxing day",
            Christmas.AddDays(1),
            new TimeOnly(9, 15),
            null,
            new Dictionary<Guid, RecipeYield>()
        );

        await Assert.That(changed.Name).IsEqualTo("Boxing day");
        await Assert.That(changed.Date).IsEqualTo(Christmas.AddDays(1));
        await Assert.That(changed.ServeTime).IsEqualTo(new TimeOnly(9, 15));
        await Assert.That(changed.Dishes).IsEquivalentTo(menu.Dishes);
    }

    [Test]
    public async Task A_dish_goes_last()
    {
        var menu = CreateDinnerMenu(CreateDish("Soup"), CreateDish("Bread"));

        var added = MenuRules.AddDish(menu, CreateDish("Pie"));

        await Assert
            .That(added.Dishes.Select(d => d.Title))
            .IsEquivalentTo(["Soup", "Bread", "Pie"], CollectionOrdering.Matching);
    }

    [Test]
    [Arguments(0, "Pie,Soup,Bread")]
    [Arguments(1, "Soup,Pie,Bread")]
    [Arguments(2, "Soup,Bread,Pie")]
    [Arguments(99, "Soup,Bread,Pie")]
    [Arguments(-3, "Pie,Soup,Bread")]
    public async Task A_dish_goes_at_the_position_asked_for_kept_within_the_menu(
        int position,
        string order
    )
    {
        var menu = CreateDinnerMenu(CreateDish("Soup"), CreateDish("Bread"));

        var added = MenuRules.AddDish(menu, CreateDish("Pie"), position);

        await Assert.That(string.Join(",", added.Dishes.Select(d => d.Title))).IsEqualTo(order);
    }

    [Test]
    public async Task A_recipe_is_on_a_menu_once()
    {
        var recipe = Guid.NewGuid();
        var menu = CreateDinnerMenu(CreateDish("Soup", recipe));

        await Assert
            .That(MenuRules.FindAddDishProblem(menu, recipe))
            .IsEqualTo(MenuDishProblem.RecipeOnMenu);
        await Assert.That(MenuRules.FindAddDishProblem(menu, Guid.NewGuid())).IsNull();
    }

    [Test]
    public async Task A_menu_holds_30_dishes_and_not_a_31st()
    {
        var full = CreateDinnerMenu([
            .. Enumerable.Range(0, MenuRules.MaxDishes).Select(i => CreateDish($"D{i}")),
        ]);
        var almost = CreateDinnerMenu([
            .. Enumerable.Range(0, MenuRules.MaxDishes - 1).Select(i => CreateDish($"D{i}")),
        ]);

        await Assert
            .That(MenuRules.FindAddDishProblem(full, Guid.NewGuid()))
            .IsEqualTo(MenuDishProblem.Full);
        await Assert.That(MenuRules.FindAddDishProblem(almost, Guid.NewGuid())).IsNull();
    }

    [Test]
    public async Task A_dishes_scale_changes_and_nothing_else_does()
    {
        var soup = CreateDish("Soup");
        var bread = CreateDish("Bread");
        var menu = CreateDinnerMenu(soup, bread);

        var changed = MenuRules.SetScale(menu, soup.Id, new Rational(2, 1));

        await Assert.That(changed!.Dishes[0].Scale).IsEqualTo(new Rational(2, 1));
        await Assert.That(changed.Dishes[1]).IsEqualTo(bread);
        await Assert.That(MenuRules.SetScale(menu, Guid.NewGuid(), Rational.One)).IsNull();
    }

    [Test]
    public async Task Removing_a_dish_takes_only_that_dish_and_an_unknown_dish_is_null()
    {
        var soup = CreateDish("Soup");
        var bread = CreateDish("Bread");
        var menu = CreateDinnerMenu(soup, bread);

        var removed = MenuRules.RemoveDish(menu, soup.Id);

        await Assert.That(removed!.Dishes).IsEquivalentTo([bread]);
        await Assert.That(MenuRules.RemoveDish(menu, Guid.NewGuid())).IsNull();
    }

    [Test]
    public async Task A_dish_whose_recipe_is_gone_reads_as_gone_and_is_not_in_the_timeline_or_untimed()
    {
        var soup = CreateDish("Soup");
        var menu = CreateDinnerMenu(soup);

        var view = MenuRules.BuildView(menu, new Dictionary<Guid, RecipeListing>());

        await Assert.That(view.Dishes.Single().RecipeGone).IsTrue();
        await Assert.That(view.Dishes.Single().Title).IsEqualTo("Soup");
        await Assert.That(view.Timeline.UntimedDishIds).IsEmpty();
        await Assert
            .That(view.Timeline.Entries.Select(e => e.Kind))
            .IsEquivalentTo([MenuTimelineKind.Serve]);
    }

    [Test]
    public async Task A_dish_whose_recipe_exists_reads_with_the_recipes_current_title_and_times()
    {
        var turkey = CreateDish("Turkey");
        var menu = CreateDinnerMenu(turkey);
        var listing = new RecipeListing(
            turkey.RecipeId,
            "Roast turkey",
            DateTimeOffset.UnixEpoch,
            TotalMinutes: 300
        );

        var view = MenuRules.BuildView(
            menu,
            new Dictionary<Guid, RecipeListing> { [listing.Id] = listing }
        );

        await Assert.That(view.Dishes.Single().RecipeGone).IsFalse();
        await Assert.That(view.Dishes.Single().Title).IsEqualTo("Roast turkey");
        await Assert
            .That(view.Timeline.Entries.First().At)
            .IsEqualTo(new DateTime(2026, 12, 25, 12, 0, 0));
    }

    [Test]
    public async Task Scale_does_not_change_the_timeline()
    {
        var turkey = CreateDish("Turkey", scale: new Rational(2, 1));
        var listing = new RecipeListing(
            turkey.RecipeId,
            "Turkey",
            DateTimeOffset.UnixEpoch,
            TotalMinutes: 270
        );
        var listings = new Dictionary<Guid, RecipeListing> { [listing.Id] = listing };

        var doubled = MenuRules.BuildView(CreateDinnerMenu(turkey), listings).Timeline;
        var single = MenuRules
            .BuildView(CreateDinnerMenu(turkey with { Scale = Rational.One }), listings)
            .Timeline;

        await Assert
            .That(doubled.Entries.Select(e => e.At))
            .IsEquivalentTo(single.Entries.Select(e => e.At));
    }
}
