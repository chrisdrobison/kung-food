using KungFood.Domain.Planning;
using KungFood.Kitchen;
using static KungFood.Specs.Rules.Planning.PlanningExamples;

namespace KungFood.Specs.Rules.Planning;

public class LeftoversInTheWeekPlan
{
    [Test]
    public async Task Leftovers_on_a_later_day_or_later_the_same_day_are_in_order()
    {
        var dal = CreateRecipeMeal(GetDayOfWeek(1), "Dal");

        var later = CreatePlan(dal, CreateLeftoversMeal(dal, GetDayOfWeek(3)));
        var same = CreatePlan(dal, CreateLeftoversMeal(dal, GetDayOfWeek(1)));

        await Assert.That(WeekPlanRules.FindLeftoversProblem(later)).IsNull();
        await Assert.That(WeekPlanRules.FindLeftoversProblem(same)).IsNull();
        await Assert.That(WeekPlanRules.FindLeftoversProblem(Empty)).IsNull();
    }

    [Test]
    public async Task Leftovers_on_an_earlier_day_are_before_their_source()
    {
        var dal = CreateRecipeMeal(GetDayOfWeek(1), "Dal");

        var plan = CreatePlan(dal, CreateLeftoversMeal(dal, GetDayOfWeek(0)));

        await Assert
            .That(WeekPlanRules.FindLeftoversProblem(plan))
            .IsEqualTo(LeftoversProblem.BeforeSource);
    }

    [Test]
    public async Task Leftovers_moved_before_their_meal_on_the_same_day_are_before_their_source()
    {
        var dal = CreateRecipeMeal(GetDayOfWeek(1), "Dal");
        var leftovers = CreateLeftoversMeal(dal, GetDayOfWeek(1));
        var plan = CreatePlan(dal, leftovers);

        var moved = WeekPlanRules.Place(plan, leftovers.Id, GetDayOfWeek(1), 0)!;

        await Assert
            .That(WeekPlanRules.FindLeftoversProblem(moved))
            .IsEqualTo(LeftoversProblem.BeforeSource);
    }

    [Test]
    public async Task A_source_moved_after_its_leftovers_leaves_them_before_it()
    {
        var dal = CreateRecipeMeal(GetDayOfWeek(1), "Dal");
        var plan = CreatePlan(dal, CreateLeftoversMeal(dal, GetDayOfWeek(3)));

        var toFriday = WeekPlanRules.Place(plan, dal.Id, GetDayOfWeek(4), 0)!;

        await Assert
            .That(WeekPlanRules.FindLeftoversProblem(toFriday))
            .IsEqualTo(LeftoversProblem.BeforeSource);
    }

    [Test]
    public async Task A_source_cannot_sit_between_two_of_its_leftovers_on_one_day_nor_after_the_last()
    {
        var dal = CreateRecipeMeal(GetDayOfWeek(1), "Dal");
        var plan = CreatePlan(
            dal,
            CreateLeftoversMeal(dal, GetDayOfWeek(1)),
            CreateLeftoversMeal(dal, GetDayOfWeek(1))
        );

        var between = WeekPlanRules.Place(plan, dal.Id, GetDayOfWeek(1), 1)!;
        var last = WeekPlanRules.Place(plan, dal.Id, GetDayOfWeek(1), 9)!;

        await Assert
            .That(WeekPlanRules.FindLeftoversProblem(between))
            .IsEqualTo(LeftoversProblem.BeforeSource);
        await Assert
            .That(WeekPlanRules.FindLeftoversProblem(last))
            .IsEqualTo(LeftoversProblem.BeforeSource);
    }

    [Test]
    public async Task Leftovers_of_eating_out_or_of_leftovers_have_no_valid_source()
    {
        var dal = CreateRecipeMeal(GetDayOfWeek(1), "Dal");
        var outMeal = CreateEatingOutMeal(GetDayOfWeek(2));
        var leftovers = CreateLeftoversMeal(dal, GetDayOfWeek(3));
        var base_ = CreatePlan(dal, outMeal, leftovers);

        var ofOut = WeekPlanRules.Add(base_, CreateLeftoversMeal(outMeal, GetDayOfWeek(4)));
        var ofLeftovers = WeekPlanRules.Add(base_, CreateLeftoversMeal(leftovers, GetDayOfWeek(4)));

        await Assert
            .That(WeekPlanRules.FindLeftoversProblem(ofOut))
            .IsEqualTo(LeftoversProblem.SourceNotRecipe);
        await Assert
            .That(WeekPlanRules.FindLeftoversProblem(ofLeftovers))
            .IsEqualTo(LeftoversProblem.SourceNotRecipe);
    }

    [Test]
    public async Task Leftovers_of_a_meal_the_plan_does_not_have_have_no_source()
    {
        var elsewhere = CreateRecipeMeal(GetDayOfWeek(1), "Dal");

        var plan = CreatePlan(CreateLeftoversMeal(elsewhere, GetDayOfWeek(3)));

        await Assert
            .That(WeekPlanRules.FindLeftoversProblem(plan))
            .IsEqualTo(LeftoversProblem.SourceMissing);
    }

    [Test]
    public async Task One_meal_can_have_two_leftovers()
    {
        var dal = CreateRecipeMeal(GetDayOfWeek(1), "Dal");
        var plan = CreatePlan(
            dal,
            CreateLeftoversMeal(dal, GetDayOfWeek(3)),
            CreateLeftoversMeal(dal, GetDayOfWeek(2))
        );

        await Assert.That(WeekPlanRules.CountLeftovers(plan, dal.Id)).IsEqualTo(2);
        await Assert.That(WeekPlanRules.FindLeftoversProblem(plan)).IsNull();
    }

    [Test]
    public async Task Raising_the_scale_of_a_source_changes_only_a_recipe_meal()
    {
        var dal = CreateRecipeMeal(GetDayOfWeek(1), "Dal");
        var outMeal = CreateEatingOutMeal(GetDayOfWeek(2));
        var leftovers = CreateLeftoversMeal(dal, GetDayOfWeek(3));
        var plan = CreatePlan(dal, outMeal, leftovers);

        var raised = WeekPlanRules.SetScale(plan, dal.Id, new Rational(2))!;

        await Assert.That(WeekPlanRules.Find(raised, dal.Id)!.Scale).IsEqualTo(new Rational(2));
        await Assert.That(WeekPlanRules.Find(raised, leftovers.Id)!.Scale).IsEqualTo(Rational.One);
        await Assert.That(WeekPlanRules.SetScale(plan, outMeal.Id, new Rational(2))).IsNull();
        await Assert.That(WeekPlanRules.SetScale(plan, leftovers.Id, new Rational(2))).IsNull();
        await Assert.That(WeekPlanRules.SetScale(plan, Guid.NewGuid(), new Rational(2))).IsNull();
    }

    [Test]
    public async Task Leftovers_that_name_no_meal_have_no_problem_anywhere_in_the_week()
    {
        var dal = CreateRecipeMeal(GetDayOfWeek(3), "Dal");

        var plan = CreatePlan(
            dal,
            CreateUnlinkedLeftoversMeal(GetDayOfWeek(0)),
            CreateUnlinkedLeftoversMeal(GetDayOfWeek(6))
        );

        await Assert.That(WeekPlanRules.FindLeftoversProblem(plan)).IsNull();
    }
}
