using KungFood.Domain.Planning;
using TUnit.Assertions.Enums;
using static KungFood.Specs.Rules.Planning.PlanningExamples;

namespace KungFood.Specs.Rules.Planning;

public class RemovingPlannedMeals
{
    [Test]
    public async Task Removing_a_meal_closes_the_gap_in_its_day()
    {
        var bread = CreateRecipeMeal(GetDayOfWeek(1), "Bread");
        var plan = CreatePlan(
            CreateRecipeMeal(GetDayOfWeek(1), "Soup"),
            bread,
            CreateRecipeMeal(GetDayOfWeek(1), "Pie")
        );

        var removed = WeekPlanRules.Remove(plan, bread.Id)!;

        await Assert
            .That(GetTitles(removed, GetDayOfWeek(1)))
            .IsEquivalentTo(["Soup", "Pie"], CollectionOrdering.Matching);
        await Assert.That(GetPositions(removed, GetDayOfWeek(1))).IsEquivalentTo([0, 1]);
    }

    [Test]
    public async Task Removing_the_source_removes_its_leftovers_and_closes_the_gaps_where_they_were()
    {
        var dal = CreateRecipeMeal(GetDayOfWeek(1), "Dal");
        var plan = CreatePlan(
            dal,
            CreateLeftoversMeal(dal, GetDayOfWeek(3)),
            CreateLeftoversMeal(dal, GetDayOfWeek(3)),
            CreateRecipeMeal(GetDayOfWeek(3), "Rice"),
            CreateRecipeMeal(GetDayOfWeek(1), "Pie")
        );
        await Assert.That(WeekPlanRules.CountLeftovers(plan, dal.Id)).IsEqualTo(2);

        var removed = WeekPlanRules.Remove(plan, dal.Id)!;

        await Assert.That(removed.Meals.Count).IsEqualTo(2);
        await Assert.That(GetPositions(removed, GetDayOfWeek(1))).IsEquivalentTo([0]);
        await Assert.That(GetPositions(removed, GetDayOfWeek(3))).IsEquivalentTo([0]);
        await Assert.That(GetTitles(removed, GetDayOfWeek(3))).IsEquivalentTo(["Rice"]);
    }

    [Test]
    public async Task Removing_leftovers_leaves_their_source_as_it_was()
    {
        var dal = CreateRecipeMeal(GetDayOfWeek(1), "Dal", scale: new Kitchen.Rational(2));
        var leftovers = CreateLeftoversMeal(dal, GetDayOfWeek(3));
        var plan = CreatePlan(dal, leftovers);

        var removed = WeekPlanRules.Remove(plan, leftovers.Id)!;

        await Assert.That(removed.Meals.Single()).IsEqualTo(GetMealAt(plan, GetDayOfWeek(1), 0));
        await Assert.That(WeekPlanRules.CountLeftovers(removed, dal.Id)).IsEqualTo(0);
    }

    [Test]
    public async Task A_meal_the_plan_does_not_have_cannot_be_removed()
    {
        await Assert
            .That(
                WeekPlanRules.Remove(
                    CreatePlan(CreateEatingOutMeal(GetDayOfWeek(1))),
                    Guid.NewGuid()
                )
            )
            .IsNull();
    }

    [Test]
    public async Task Removing_a_recipe_meal_keeps_leftovers_that_name_no_meal()
    {
        var dal = CreateRecipeMeal(GetDayOfWeek(1), "Dal");
        var leftovers = CreateUnlinkedLeftoversMeal(GetDayOfWeek(3));
        var plan = CreatePlan(dal, leftovers);

        var removed = WeekPlanRules.Remove(plan, dal.Id)!;

        await Assert.That(removed.Meals.Select(m => m.Id)).IsEquivalentTo([leftovers.Id]);
    }
}
