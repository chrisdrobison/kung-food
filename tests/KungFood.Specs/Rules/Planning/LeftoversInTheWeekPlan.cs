using KungFood.Domain.Planning;
using KungFood.Kitchen;
using static KungFood.Specs.Rules.Planning.PlanningExamples;

namespace KungFood.Specs.Rules.Planning;

public class LeftoversInTheWeekPlan
{
    [Test]
    public async Task Leftovers_on_a_later_day_or_later_the_same_day_are_in_order()
    {
        var dal = RecipeMeal(Day(1), "Dal");

        var later = Planned(dal, LeftoversOf(dal, Day(3)));
        var same = Planned(dal, LeftoversOf(dal, Day(1)));

        await Assert.That(WeekPlanRules.ProblemWithLeftovers(later)).IsNull();
        await Assert.That(WeekPlanRules.ProblemWithLeftovers(same)).IsNull();
        await Assert.That(WeekPlanRules.ProblemWithLeftovers(Empty)).IsNull();
    }

    [Test]
    public async Task Leftovers_on_an_earlier_day_are_before_their_source()
    {
        var dal = RecipeMeal(Day(1), "Dal");

        var plan = Planned(dal, LeftoversOf(dal, Day(0)));

        await Assert
            .That(WeekPlanRules.ProblemWithLeftovers(plan))
            .IsEqualTo(LeftoversProblem.BeforeSource);
    }

    [Test]
    public async Task Leftovers_moved_before_their_meal_on_the_same_day_are_before_their_source()
    {
        var dal = RecipeMeal(Day(1), "Dal");
        var leftovers = LeftoversOf(dal, Day(1));
        var plan = Planned(dal, leftovers);

        var moved = WeekPlanRules.Place(plan, leftovers.Id, Day(1), 0)!;

        await Assert
            .That(WeekPlanRules.ProblemWithLeftovers(moved))
            .IsEqualTo(LeftoversProblem.BeforeSource);
    }

    [Test]
    public async Task A_source_moved_after_its_leftovers_leaves_them_before_it()
    {
        var dal = RecipeMeal(Day(1), "Dal");
        var plan = Planned(dal, LeftoversOf(dal, Day(3)));

        var toFriday = WeekPlanRules.Place(plan, dal.Id, Day(4), 0)!;

        await Assert
            .That(WeekPlanRules.ProblemWithLeftovers(toFriday))
            .IsEqualTo(LeftoversProblem.BeforeSource);
    }

    [Test]
    public async Task A_source_cannot_sit_between_two_of_its_leftovers_on_one_day_nor_after_the_last()
    {
        var dal = RecipeMeal(Day(1), "Dal");
        var plan = Planned(dal, LeftoversOf(dal, Day(1)), LeftoversOf(dal, Day(1)));

        var between = WeekPlanRules.Place(plan, dal.Id, Day(1), 1)!;
        var last = WeekPlanRules.Place(plan, dal.Id, Day(1), 9)!;

        await Assert
            .That(WeekPlanRules.ProblemWithLeftovers(between))
            .IsEqualTo(LeftoversProblem.BeforeSource);
        await Assert
            .That(WeekPlanRules.ProblemWithLeftovers(last))
            .IsEqualTo(LeftoversProblem.BeforeSource);
    }

    [Test]
    public async Task Leftovers_of_eating_out_or_of_leftovers_have_no_valid_source()
    {
        var dal = RecipeMeal(Day(1), "Dal");
        var outMeal = EatingOut(Day(2));
        var leftovers = LeftoversOf(dal, Day(3));
        var base_ = Planned(dal, outMeal, leftovers);

        var ofOut = WeekPlanRules.Add(base_, LeftoversOf(outMeal, Day(4)));
        var ofLeftovers = WeekPlanRules.Add(base_, LeftoversOf(leftovers, Day(4)));

        await Assert
            .That(WeekPlanRules.ProblemWithLeftovers(ofOut))
            .IsEqualTo(LeftoversProblem.SourceNotRecipe);
        await Assert
            .That(WeekPlanRules.ProblemWithLeftovers(ofLeftovers))
            .IsEqualTo(LeftoversProblem.SourceNotRecipe);
    }

    [Test]
    public async Task Leftovers_of_a_meal_the_plan_does_not_have_have_no_source()
    {
        var elsewhere = RecipeMeal(Day(1), "Dal");

        var plan = Planned(LeftoversOf(elsewhere, Day(3)));

        await Assert
            .That(WeekPlanRules.ProblemWithLeftovers(plan))
            .IsEqualTo(LeftoversProblem.SourceMissing);
    }

    [Test]
    public async Task One_meal_can_have_two_leftovers()
    {
        var dal = RecipeMeal(Day(1), "Dal");
        var plan = Planned(dal, LeftoversOf(dal, Day(3)), LeftoversOf(dal, Day(2)));

        await Assert.That(WeekPlanRules.LeftoversCount(plan, dal.Id)).IsEqualTo(2);
        await Assert.That(WeekPlanRules.ProblemWithLeftovers(plan)).IsNull();
    }

    [Test]
    public async Task Raising_the_scale_of_a_source_changes_only_a_recipe_meal()
    {
        var dal = RecipeMeal(Day(1), "Dal");
        var outMeal = EatingOut(Day(2));
        var leftovers = LeftoversOf(dal, Day(3));
        var plan = Planned(dal, outMeal, leftovers);

        var raised = WeekPlanRules.SetScale(plan, dal.Id, new Rational(2))!;

        await Assert.That(WeekPlanRules.Find(raised, dal.Id)!.Scale).IsEqualTo(new Rational(2));
        await Assert.That(WeekPlanRules.Find(raised, leftovers.Id)!.Scale).IsEqualTo(Rational.One);
        await Assert.That(WeekPlanRules.SetScale(plan, outMeal.Id, new Rational(2))).IsNull();
        await Assert.That(WeekPlanRules.SetScale(plan, leftovers.Id, new Rational(2))).IsNull();
        await Assert.That(WeekPlanRules.SetScale(plan, Guid.NewGuid(), new Rational(2))).IsNull();
    }
}
