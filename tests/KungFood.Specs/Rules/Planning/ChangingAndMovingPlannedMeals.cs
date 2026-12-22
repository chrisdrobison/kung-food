using KungFood.Domain.Planning;
using KungFood.Kitchen;
using TUnit.Assertions.Enums;
using static KungFood.Specs.Rules.Planning.PlanningExamples;

namespace KungFood.Specs.Rules.Planning;

public class ChangingAndMovingPlannedMeals
{
    [Test]
    public async Task A_change_replaces_the_scale_the_eaters_and_the_note_of_a_recipe_meal_and_nothing_else()
    {
        var robin = Guid.NewGuid();
        var chili = CreateRecipeMeal(GetDayOfWeek(1), "Chili", scale: new Rational(2), note: "Hot");
        var plan = CreatePlan(chili);

        var changed = WeekPlanRules.Change(
            plan,
            chili.Id,
            new Rational(3, 2),
            [robin],
            "Less spice"
        )!;

        var meal = WeekPlanRules.Find(changed, chili.Id)!;
        await Assert.That(meal.Scale).IsEqualTo(new Rational(3, 2));
        await Assert.That(meal.EaterIds).IsEquivalentTo([robin]);
        await Assert.That(meal.Note).IsEqualTo("Less spice");
        await Assert.That(meal.Day).IsEqualTo(GetDayOfWeek(1));
        await Assert.That(meal.RecipeTitle).IsEqualTo("Chili");
    }

    [Test]
    public async Task Eating_out_and_leftovers_keep_their_scale_at_one_whatever_a_change_sends()
    {
        var source = CreateRecipeMeal(GetDayOfWeek(1), "Dal");
        var outMeal = CreateEatingOutMeal(GetDayOfWeek(2));
        var leftovers = CreateLeftoversMeal(source, GetDayOfWeek(3));
        var plan = CreatePlan(source, outMeal, leftovers);

        var changed = WeekPlanRules.Change(plan, outMeal.Id, new Rational(4), [], "Date night")!;
        changed = WeekPlanRules.Change(changed, leftovers.Id, new Rational(5), [], "Packed lunch")!;

        await Assert.That(WeekPlanRules.Find(changed, outMeal.Id)!.Scale).IsEqualTo(Rational.One);
        await Assert.That(WeekPlanRules.Find(changed, outMeal.Id)!.Note).IsEqualTo("Date night");
        var kept = WeekPlanRules.Find(changed, leftovers.Id)!;
        await Assert.That(kept.Scale).IsEqualTo(Rational.One);
        await Assert.That(kept.Note).IsEqualTo("Packed lunch");
        await Assert.That(kept.LeftoversOf).IsEqualTo(source.Id);
    }

    [Test]
    public async Task Moving_a_meal_to_another_day_takes_it_off_its_day_and_puts_it_last_when_the_position_is_past_the_end()
    {
        var soup = CreateRecipeMeal(GetDayOfWeek(1), "Soup");
        var plan = CreatePlan(
            soup,
            CreateRecipeMeal(GetDayOfWeek(1), "Pie"),
            CreateRecipeMeal(GetDayOfWeek(4), "Bread")
        );

        var moved = WeekPlanRules.Place(plan, soup.Id, GetDayOfWeek(4), 99)!;

        await Assert
            .That(GetTitles(moved, GetDayOfWeek(1)))
            .IsEquivalentTo(["Pie"], CollectionOrdering.Matching);
        await Assert
            .That(GetTitles(moved, GetDayOfWeek(4)))
            .IsEquivalentTo(["Bread", "Soup"], CollectionOrdering.Matching);
        await Assert.That(GetPositions(moved, GetDayOfWeek(1))).IsEquivalentTo([0]);
        await Assert.That(GetPositions(moved, GetDayOfWeek(4))).IsEquivalentTo([0, 1]);
    }

    [Test]
    public async Task Moving_a_meal_to_the_first_place_of_another_day_puts_it_before_the_others()
    {
        var soup = CreateRecipeMeal(GetDayOfWeek(1), "Soup");
        var plan = CreatePlan(soup, CreateRecipeMeal(GetDayOfWeek(3), "Bread"));

        var moved = WeekPlanRules.Place(plan, soup.Id, GetDayOfWeek(3), 0)!;

        await Assert
            .That(GetTitles(moved, GetDayOfWeek(3)))
            .IsEquivalentTo(["Soup", "Bread"], CollectionOrdering.Matching);
        await Assert.That(GetTitles(moved, GetDayOfWeek(1))).IsEmpty();
    }

    [Test]
    public async Task Reordering_within_a_day_counts_the_day_without_the_meal_and_keeps_the_positions_dense()
    {
        var soup = CreateRecipeMeal(GetDayOfWeek(1), "Soup");
        var plan = CreatePlan(
            soup,
            CreateRecipeMeal(GetDayOfWeek(1), "Bread"),
            CreateRecipeMeal(GetDayOfWeek(1), "Pie")
        );

        var afterOne = WeekPlanRules.Place(plan, soup.Id, GetDayOfWeek(1), 1)!;
        var afterTwo = WeekPlanRules.Place(afterOne, soup.Id, GetDayOfWeek(1), 2)!;
        var afterThree = WeekPlanRules.Place(afterTwo, soup.Id, GetDayOfWeek(1), 0)!;

        await Assert
            .That(GetTitles(afterOne, GetDayOfWeek(1)))
            .IsEquivalentTo(["Bread", "Soup", "Pie"], CollectionOrdering.Matching);
        await Assert
            .That(GetTitles(afterTwo, GetDayOfWeek(1)))
            .IsEquivalentTo(["Bread", "Pie", "Soup"], CollectionOrdering.Matching);
        await Assert
            .That(GetTitles(afterThree, GetDayOfWeek(1)))
            .IsEquivalentTo(["Soup", "Bread", "Pie"], CollectionOrdering.Matching);
        await Assert.That(GetPositions(afterTwo, GetDayOfWeek(1))).IsEquivalentTo([0, 1, 2]);
    }

    [Test]
    public async Task A_meal_the_plan_does_not_have_cannot_be_changed_or_moved()
    {
        var plan = CreatePlan(CreateEatingOutMeal(GetDayOfWeek(1)));

        await Assert
            .That(WeekPlanRules.Change(plan, Guid.NewGuid(), Rational.One, [], null))
            .IsNull();
        await Assert.That(WeekPlanRules.Place(plan, Guid.NewGuid(), GetDayOfWeek(2), 0)).IsNull();
    }
}
