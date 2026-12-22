using KungFood.Domain.Planning;
using KungFood.Kitchen;
using static KungFood.Specs.Rules.Planning.PlanningExamples;

namespace KungFood.Specs.Rules.Planning;

public class WeekShares
{
    private static Guid[] GetIds(WeekPlan plan) => [.. plan.Meals.Select(m => m.Id)];

    [Test]
    public async Task A_recipe_planned_twice_is_one_share_at_the_exact_sum_of_its_scales()
    {
        var bread = Guid.NewGuid();
        var plan = CreatePlan(
            CreateRecipeMeal(GetDayOfWeek(1), "Bread", bread),
            CreateRecipeMeal(GetDayOfWeek(4), "Bread", bread, new Rational(2)),
            CreateRecipeMeal(GetDayOfWeek(5), "Bread", bread, new Rational(1, 3))
        );

        var shares = WeekShopping.SumRecipeScales(plan, GetIds(plan));

        await Assert.That(shares.Single().RecipeId).IsEqualTo(bread);
        await Assert.That(shares.Single().Scale).IsEqualTo(new Rational(10, 3));
    }

    [Test]
    public async Task Shares_come_in_the_order_the_plan_first_has_the_recipes()
    {
        var soup = Guid.NewGuid();
        var bread = Guid.NewGuid();
        var plan = CreatePlan(
            CreateRecipeMeal(GetDayOfWeek(0), "Soup", soup),
            CreateRecipeMeal(GetDayOfWeek(1), "Bread", bread),
            CreateRecipeMeal(GetDayOfWeek(2), "Soup", soup)
        );

        var shares = WeekShopping.SumRecipeScales(plan, GetIds(plan));

        await Assert
            .That(shares.Select(s => s.RecipeId))
            .IsEquivalentTo([soup, bread], TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task Only_the_named_meals_count()
    {
        var soup = CreateRecipeMeal(GetDayOfWeek(0), "Soup");
        var bread = CreateRecipeMeal(GetDayOfWeek(3), "Bread");
        var plan = CreatePlan(soup, bread);

        var shares = WeekShopping.SumRecipeScales(plan, [bread.Id]);

        await Assert.That(shares.Select(s => s.RecipeId)).IsEquivalentTo([bread.RecipeId!.Value]);
    }

    [Test]
    public async Task Eating_out_and_leftovers_add_nothing()
    {
        var bread = CreateRecipeMeal(GetDayOfWeek(1), "Bread", scale: new Rational(2));
        var plan = CreatePlan(
            bread,
            CreateEatingOutMeal(GetDayOfWeek(2)),
            CreateLeftoversMeal(bread, GetDayOfWeek(3))
        );

        var shares = WeekShopping.SumRecipeScales(plan, GetIds(plan));

        await Assert.That(shares.Single().Scale).IsEqualTo(new Rational(2));
        await Assert.That(WeekShopping.SumRecipeScales(plan, [plan.Meals[2].Id])).IsEmpty();
    }

    [Test]
    public async Task An_id_the_plan_does_not_have_is_ignored_and_no_ids_make_no_share()
    {
        var plan = CreatePlan(CreateRecipeMeal(GetDayOfWeek(1), "Bread"));

        await Assert.That(WeekShopping.SumRecipeScales(plan, [Guid.NewGuid()])).IsEmpty();
        await Assert.That(WeekShopping.SumRecipeScales(plan, [])).IsEmpty();
    }
}
