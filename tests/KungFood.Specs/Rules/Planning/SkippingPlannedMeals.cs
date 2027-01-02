using KungFood.Domain.Planning;
using static KungFood.Specs.Rules.Planning.PlanningExamples;

namespace KungFood.Specs.Rules.Planning;

public class SkippingPlannedMeals
{
    [Test]
    public async Task A_meal_that_is_not_a_recipe_meal_can_be_neither_skipped_nor_unskipped()
    {
        var dal = CreateRecipeMeal(GetDayOfWeek(1), "Dal");

        foreach (
            var meal in new[]
            {
                CreateEatingOutMeal(GetDayOfWeek(1)),
                CreateLeftoversMeal(dal, GetDayOfWeek(2)),
                CreateUnlinkedLeftoversMeal(GetDayOfWeek(2)),
                CreateCustomMeal(GetDayOfWeek(3), "Frozen pizza"),
            }
        )
        {
            await Assert
                .That(WeekPlanRules.FindSkipProblem(meal, true, GetDayOfWeek(6)))
                .IsEqualTo(SkipProblem.NotRecipeMeal);
            await Assert
                .That(WeekPlanRules.FindSkipProblem(meal, false, GetDayOfWeek(6)))
                .IsEqualTo(SkipProblem.NotRecipeMeal);
        }
    }

    [Test]
    public async Task A_meal_can_be_skipped_on_its_day_and_after_it_but_not_before()
    {
        var dal = CreateRecipeMeal(GetDayOfWeek(1), "Dal");

        await Assert
            .That(WeekPlanRules.FindSkipProblem(dal, true, GetDayOfWeek(0)))
            .IsEqualTo(SkipProblem.Future);
        await Assert.That(WeekPlanRules.FindSkipProblem(dal, true, GetDayOfWeek(1))).IsNull();
        await Assert.That(WeekPlanRules.FindSkipProblem(dal, true, GetDayOfWeek(2))).IsNull();
    }

    [Test]
    public async Task Taking_back_a_skip_is_never_refused_for_the_day()
    {
        var dal = CreateRecipeMeal(GetDayOfWeek(1), "Dal");

        await Assert.That(WeekPlanRules.FindSkipProblem(dal, false, GetDayOfWeek(0))).IsNull();
    }

    [Test]
    public async Task Skipping_marks_the_meal_when_and_skipping_again_keeps_the_first_time()
    {
        var dal = CreateRecipeMeal(GetDayOfWeek(1), "Dal");
        var plan = CreatePlan(dal);

        var once = WeekPlanRules.Skip(plan, dal.Id, Noon)!;
        var twice = WeekPlanRules.Skip(once, dal.Id, Noon.AddHours(3))!;

        await Assert.That(WeekPlanRules.Find(once, dal.Id)!.SkippedAt).IsEqualTo(Noon);
        await Assert.That(WeekPlanRules.Find(twice, dal.Id)!.SkippedAt).IsEqualTo(Noon);
    }

    [Test]
    public async Task Taking_back_a_skip_clears_it_and_a_meal_never_skipped_is_left_as_it_was()
    {
        var dal = CreateRecipeMeal(GetDayOfWeek(1), "Dal");
        var skipped = WeekPlanRules.Skip(CreatePlan(dal), dal.Id, Noon)!;

        var undone = WeekPlanRules.Unskip(skipped, dal.Id)!;
        var again = WeekPlanRules.Unskip(undone, dal.Id)!;

        await Assert.That(WeekPlanRules.Find(undone, dal.Id)!.SkippedAt).IsNull();
        await Assert.That(again.Meals.Single().SkippedAt).IsNull();
    }

    [Test]
    public async Task Only_a_recipe_meal_of_the_plan_can_be_marked_skipped()
    {
        var outMeal = CreateEatingOutMeal(GetDayOfWeek(1));
        var plan = CreatePlan(outMeal);

        await Assert.That(WeekPlanRules.Skip(plan, outMeal.Id, Noon)).IsNull();
        await Assert.That(WeekPlanRules.Skip(plan, Guid.NewGuid(), Noon)).IsNull();
        await Assert.That(WeekPlanRules.Unskip(plan, Guid.NewGuid())).IsNull();
    }

    [Test]
    public async Task A_week_remembers_when_it_was_added_to_the_shopping_list()
    {
        var plan = WeekPlanRules.MarkAddedToShopping(
            CreatePlan(CreateEatingOutMeal(GetDayOfWeek(1))),
            Noon,
            new Dictionary<Guid, KungFood.Kitchen.Rational>()
        );

        await Assert.That(plan.AddedToShoppingAt).IsEqualTo(Noon);
        await Assert.That(plan.Meals.Count).IsEqualTo(1);
    }
}
