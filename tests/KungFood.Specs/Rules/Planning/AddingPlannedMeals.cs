using KungFood.Domain.Planning;
using TUnit.Assertions.Enums;
using static KungFood.Specs.Rules.Planning.PlanningExamples;

namespace KungFood.Specs.Rules.Planning;

public class AddingPlannedMeals
{
    [Test]
    public async Task A_meal_is_put_at_the_end_of_its_day_and_the_positions_have_no_gaps()
    {
        var plan = Planned(
            RecipeMeal(Day(2), "Soup"),
            RecipeMeal(Day(2), "Bread"),
            RecipeMeal(Day(2), "Pie")
        );

        await Assert
            .That(Titles(plan, Day(2)))
            .IsEquivalentTo(["Soup", "Bread", "Pie"], CollectionOrdering.Matching);
        await Assert.That(Positions(plan, Day(2))).IsEquivalentTo([0, 1, 2]);
    }

    [Test]
    public async Task A_meal_of_another_day_leaves_the_positions_of_a_day_as_they_are()
    {
        var plan = Planned(
            RecipeMeal(Day(1), "Soup"),
            RecipeMeal(Day(3), "Bread"),
            RecipeMeal(Day(1), "Pie")
        );

        await Assert
            .That(Titles(plan, Day(1)))
            .IsEquivalentTo(["Soup", "Pie"], CollectionOrdering.Matching);
        await Assert.That(Positions(plan, Day(3))).IsEquivalentTo([0]);
        await Assert
            .That(plan.Meals.Select(m => m.Day))
            .IsEquivalentTo([Day(1), Day(1), Day(3)], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Adding_a_meal_changes_no_other_meal()
    {
        var soup = RecipeMeal(Day(1), "Soup", note: "hot");
        var before = Planned(soup);

        var after = WeekPlanRules.Add(before, EatingOut(Day(1)));

        await Assert.That(WeekPlanRules.Find(after, soup.Id)).IsEqualTo(before.Meals.Single());
        await Assert.That(before.Meals.Count).IsEqualTo(1);
    }

    [Test]
    public async Task A_day_is_counted_by_its_own_meals_only()
    {
        var plan = Planned(EatingOut(Day(4)), EatingOut(Day(4)), EatingOut(Day(5)));

        await Assert.That(WeekPlanRules.CountMealsOn(plan, Day(4))).IsEqualTo(2);
        await Assert.That(WeekPlanRules.CountMealsOn(plan, Day(0))).IsEqualTo(0);
    }

    [Test]
    public async Task The_seven_days_from_the_Monday_are_in_the_week_and_the_days_around_them_are_not()
    {
        await Assert.That(WeekPlanRules.IsInWeek(Week, Day(0))).IsTrue();
        await Assert.That(WeekPlanRules.IsInWeek(Week, Day(6))).IsTrue();
        await Assert.That(WeekPlanRules.IsInWeek(Week, Day(-1))).IsFalse();
        await Assert.That(WeekPlanRules.IsInWeek(Week, Day(7))).IsFalse();
    }

    [Test]
    public async Task A_week_is_named_by_a_Monday_within_the_dates_kept()
    {
        await Assert.That(WeekPlanRules.FindWeekProblem(Week)).IsNull();
        await Assert.That(WeekPlanRules.FindWeekProblem(Day(1))).IsEqualTo(WeekProblem.NotMonday);
        await Assert.That(WeekPlanRules.FindWeekProblem(WeekPlanRules.EarliestMonday)).IsNull();
        await Assert.That(WeekPlanRules.FindWeekProblem(WeekPlanRules.LatestMonday)).IsNull();
        await Assert
            .That(WeekPlanRules.FindWeekProblem(WeekPlanRules.EarliestMonday.AddDays(-7)))
            .IsEqualTo(WeekProblem.OutOfRange);
        await Assert
            .That(WeekPlanRules.FindWeekProblem(WeekPlanRules.LatestMonday.AddDays(7)))
            .IsEqualTo(WeekProblem.OutOfRange);
        await Assert
            .That(
                WeekPlanRules.FindWeekProblem(
                    DateOnly.MaxValue.AddDays(-DateOnly.MaxValue.DayNumber % 7)
                )
            )
            .IsEqualTo(WeekProblem.OutOfRange);
    }

    [Test]
    public async Task The_Monday_of_a_day_is_the_Monday_on_or_before_it()
    {
        await Assert.That(WeekPlanRules.GetMonday(Day(0))).IsEqualTo(Week);
        await Assert.That(WeekPlanRules.GetMonday(Day(6))).IsEqualTo(Week);
        await Assert.That(WeekPlanRules.GetMonday(Day(7))).IsEqualTo(Day(7));
    }

    [Test]
    public async Task A_note_is_trimmed_and_nothing_left_is_no_note()
    {
        await Assert.That(WeekPlanRules.CleanNote("  Pizza place  ")).IsEqualTo("Pizza place");
        await Assert.That(WeekPlanRules.CleanNote("   ")).IsNull();
        await Assert.That(WeekPlanRules.CleanNote(null)).IsNull();
    }
}
