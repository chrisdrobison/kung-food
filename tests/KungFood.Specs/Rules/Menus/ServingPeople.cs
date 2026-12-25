using KungFood.Domain.Menus;
using KungFood.Domain.Recipes;
using KungFood.Kitchen;
using TUnit.Assertions.Enums;
using static KungFood.Specs.Rules.Menus.MenuExamples;

namespace KungFood.Specs.Rules.Menus;

public class ServingPeople
{
    private static RecipeYield CreateYield(long amount, string? unit = null, long? to = null) =>
        new(amount, to is { } high ? high : (Rational?)null, unit);

    [Test]
    [Arguments(null, true)]
    [Arguments(1, true)]
    [Arguments(100, true)]
    [Arguments(0, false)]
    [Arguments(-1, false)]
    [Arguments(101, false)]
    public async Task A_menu_is_for_nobody_said_or_1_to_100_people(int? people, bool allowed)
    {
        await Assert.That(MenuRules.IsValidPeople(people)).IsEqualTo(allowed);
    }

    [Test]
    [Arguments(4, null, 2, 1)]
    [Arguments(3, "servings", 8, 3)]
    [Arguments(1, "Serving", 8, 1)]
    [Arguments(2, " portions ", 4, 1)]
    [Arguments(2, "portion", 4, 1)]
    [Arguments(2, "PERSON", 4, 1)]
    [Arguments(2, "persons", 4, 1)]
    [Arguments(2, "people", 4, 1)]
    [Arguments(24, "cookies", 1, 1)]
    public async Task A_dish_starts_at_the_scale_that_serves_the_menus_people_when_its_yield_counts_servings(
        long amount,
        string? unit,
        long numerator,
        long denominator
    )
    {
        await Assert
            .That(MenuRules.ComputeStartingScale(8, CreateYield(amount, unit)))
            .IsEqualTo(new Rational(numerator, denominator));
    }

    [Test]
    public async Task The_starting_scale_counts_from_the_low_end_of_a_range()
    {
        await Assert
            .That(MenuRules.ComputeStartingScale(8, CreateYield(4, to: 6)))
            .IsEqualTo(new Rational(2, 1));
    }

    [Test]
    public async Task A_dish_starts_at_1_with_no_people_no_servings_or_a_scale_out_of_bounds()
    {
        await Assert
            .That(MenuRules.ComputeStartingScale(null, CreateYield(4)))
            .IsEqualTo(Rational.One);
        await Assert.That(MenuRules.ComputeStartingScale(8, null)).IsEqualTo(Rational.One);
        await Assert
            .That(MenuRules.ComputeStartingScale(8, new RecipeYield(null, null, "servings")))
            .IsEqualTo(Rational.One);
        await Assert
            .That(MenuRules.ComputeStartingScale(8, CreateYield(0)))
            .IsEqualTo(Rational.One);
        await Assert
            .That(MenuRules.ComputeStartingScale(1, CreateYield(2_000_003)))
            .IsEqualTo(Rational.One);
    }

    [Test]
    public async Task Changing_people_rescales_only_the_dishes_that_served_exactly_the_old_number()
    {
        var served = CreateDish("Served", scale: new Rational(2, 1));
        var fewer = CreateDish("Fewer");
        var cookies = CreateDish("Cookies", scale: new Rational(1, 3));
        var gone = CreateDish("Gone", scale: new Rational(2, 1));
        var menu = CreateDinnerMenu(served, fewer, cookies, gone) with { People = 8 };
        var yields = new Dictionary<Guid, RecipeYield>
        {
            [served.RecipeId] = CreateYield(4, to: 6),
            [fewer.RecipeId] = CreateYield(4),
            [cookies.RecipeId] = CreateYield(24, "cookies"),
        };

        var changed = MenuRules.Change(menu, menu.Name, menu.Date, menu.ServeTime, 10, yields);

        await Assert
            .That(changed.Dishes.Select(d => d.Scale.ToString()))
            .IsEquivalentTo(["5/2", "1", "1/3", "2"], CollectionOrdering.Matching);
    }

    [Test]
    [Arguments(null, 10)]
    [Arguments(8, null)]
    public async Task Saying_or_unsaying_people_changes_no_scale(int? before, int? after)
    {
        var dish = CreateDish("Soup", scale: new Rational(2, 1));
        var menu = CreateDinnerMenu(dish) with { People = before };

        var changed = MenuRules.Change(
            menu,
            menu.Name,
            menu.Date,
            menu.ServeTime,
            after,
            new Dictionary<Guid, RecipeYield> { [dish.RecipeId] = CreateYield(4) }
        );

        await Assert.That(changed.People).IsEqualTo(after);
        await Assert.That(changed.Dishes.Single().Scale).IsEqualTo(new Rational(2, 1));
    }

    [Test]
    public async Task A_rescale_that_would_leave_a_scales_bounds_keeps_the_old_scale()
    {
        var dish = CreateDish("Soup", scale: new Rational(900_000, 1));
        var menu = CreateDinnerMenu(dish) with { People = 9 };

        var changed = MenuRules.Change(
            menu,
            menu.Name,
            menu.Date,
            menu.ServeTime,
            100,
            new Dictionary<Guid, RecipeYield>
            {
                [dish.RecipeId] = new(new Rational(1, 100_000), null, null),
            }
        );

        await Assert.That(changed.Dishes.Single().Scale).IsEqualTo(new Rational(900_000, 1));
    }
}
