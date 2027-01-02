using KungFood.Domain.Planning;
using KungFood.Kitchen;
using static KungFood.Specs.Rules.Planning.PlanningExamples;

namespace KungFood.Specs.Rules.Planning;

public class ShoppedMeals
{
    private static WeekPlan MarkAll(WeekPlan plan) =>
        WeekPlanRules.MarkAddedToShopping(
            plan,
            Noon,
            WeekShopping.FindMealScales(
                plan,
                [.. plan.Meals.Select(m => m.Id)],
                [.. plan.Meals.Select(m => m.RecipeId).OfType<Guid>()]
            )
        );

    [Test]
    public async Task A_named_recipe_meal_whose_recipe_went_on_is_shopped_and_no_other_meal_is()
    {
        var bread = CreateRecipeMeal(GetDayOfWeek(1), "Bread", scale: new Rational(2));
        var unnamed = CreateRecipeMeal(GetDayOfWeek(2), "Soup");
        var gone = CreateRecipeMeal(GetDayOfWeek(3), "Gone");
        var eatingOut = CreateEatingOutMeal(GetDayOfWeek(4));
        var leftovers = CreateLeftoversMeal(bread, GetDayOfWeek(5));
        var custom = CreateCustomMeal(GetDayOfWeek(6), "Frozen pizza");
        var plan = CreatePlan(bread, unnamed, gone, eatingOut, leftovers, custom);

        var marked = WeekPlanRules.MarkAddedToShopping(
            plan,
            Noon,
            WeekShopping.FindMealScales(
                plan,
                [bread.Id, gone.Id, eatingOut.Id, leftovers.Id, custom.Id],
                [bread.RecipeId!.Value, unnamed.RecipeId!.Value]
            )
        );

        await Assert
            .That(marked.Meals.Where(m => m.Shopped).Select(m => m.Id))
            .IsEquivalentTo([bread.Id]);
    }

    [Test]
    public async Task A_meal_whose_scale_changes_is_no_longer_shopped()
    {
        var bread = CreateRecipeMeal(GetDayOfWeek(1), "Bread");

        var changed = WeekPlanRules.SetScale(
            MarkAll(CreatePlan(bread)),
            bread.Id,
            new Rational(2)
        )!;

        await Assert.That(changed.Meals.Single().Shopped).IsFalse();
    }

    [Test]
    public async Task A_scale_changed_since_the_lines_were_read_leaves_the_meal_not_shopped()
    {
        var bread = CreateRecipeMeal(GetDayOfWeek(1), "Bread");
        var read = CreatePlan(bread);
        var scales = WeekShopping.FindMealScales(read, [bread.Id], [bread.RecipeId!.Value]);

        var marked = WeekPlanRules.MarkAddedToShopping(
            WeekPlanRules.SetScale(read, bread.Id, new Rational(3))!,
            Noon,
            scales
        );

        await Assert.That(marked.Meals.Single().Shopped).IsFalse();
    }

    [Test]
    public async Task A_shopped_meal_stays_shopped_when_it_is_moved_edited_or_skipped()
    {
        var bread = CreateRecipeMeal(GetDayOfWeek(1), "Bread");
        var plan = MarkAll(CreatePlan(bread));

        plan = WeekPlanRules.Place(plan, bread.Id, GetDayOfWeek(2), 0)!;
        plan = WeekPlanRules.Change(plan, bread.Id, Rational.One, [], "soon")!;
        plan = WeekPlanRules.Skip(plan, bread.Id, Noon)!;

        await Assert.That(plan.Meals.Single().Shopped).IsTrue();
    }
}
