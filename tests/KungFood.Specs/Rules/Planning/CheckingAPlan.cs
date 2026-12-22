using KungFood.Domain.CookLog;
using KungFood.Domain.Eaters;
using KungFood.Domain.Foods;
using KungFood.Domain.Planning;
using KungFood.Domain.Recipes;

namespace KungFood.Specs.Rules.Planning;

public class CheckingAPlan
{
    private static readonly DateOnly Monday = new(2026, 12, 14);

    private static Eater Eating(string name, params EaterFoodExclusion[] foods) =>
        new(Guid.NewGuid(), name, null, []) { FoodExclusions = foods };

    private static EaterFoodExclusion Allergy(string food) => new(food, FoodExclusionKind.Allergy);

    private static EaterFoodExclusion Avoids(string food) => new(food, FoodExclusionKind.Avoids);

    private static LineFood Line(string food) =>
        new(Guid.NewGuid(), new Food(food, food, [], FoodCategory.Vegetable, FoodAisle.Produce));

    private static CandidateRecipe Recipe(string title, int? minutes = null) =>
        new(Guid.NewGuid(), title, minutes);

    private static PlanCheckMeal Meal(int day, CandidateRecipe recipe, params Eater[] eaters) =>
        new(Monday.AddDays(day), recipe.Id, eaters);

    private static IReadOnlyList<CheckedMeal> Check(
        IReadOnlyList<PlanCheckMeal> meals,
        IReadOnlyList<CandidateRecipe> recipes,
        Dictionary<Guid, IReadOnlyList<LineFood>>? foods = null,
        IReadOnlyList<ProposalVerdict>? verdicts = null,
        Dictionary<DateOnly, int>? budgets = null
    ) =>
        PlanCheck.Check(
            meals,
            budgets ?? [],
            new PlanCheckFacts(recipes, verdicts ?? [], foods ?? [])
        );

    [Test]
    public async Task A_plan_with_no_fault_answers_each_meal_with_none()
    {
        var sam = Eating("Sam", Allergy("peanut"));
        var dal = Recipe("Dal", 30);

        var checkedPlan = Check(
            [Meal(0, dal, sam)],
            [dal],
            new() { [dal.Id] = [Line("lentil")] },
            budgets: new() { [Monday] = 45 }
        );

        var meal = checkedPlan.Single();
        await Assert.That(meal.Title).IsEqualTo("Dal");
        await Assert.That(meal.Faults).IsEmpty();
        await Assert.That(meal.Blocked).IsFalse();
    }

    [Test]
    public async Task An_allergy_of_an_eater_of_the_meal_is_blocking_and_names_the_eater_and_the_food()
    {
        var sam = Eating("Sam", Allergy("peanut"));
        var satay = Recipe("Satay");

        var meal = Check([Meal(0, satay, sam)], [satay], new() { [satay.Id] = [Line("peanut")] })
            .Single();

        var fault = meal.Faults.Single();
        await Assert.That(fault.Blocking).IsTrue();
        await Assert.That(fault.Fault.Kind).IsEqualTo(NightFaultKind.Allergy);
        await Assert.That(fault.Fault.EaterName).IsEqualTo("Sam");
        await Assert.That(fault.Fault.FoodName).IsEqualTo("peanut");
        await Assert.That(meal.Blocked).IsTrue();
    }

    [Test]
    public async Task The_same_recipe_for_a_meal_whose_eaters_do_not_include_the_allergic_eater_has_no_fault()
    {
        var sam = Eating("Sam", Allergy("peanut"));
        var robin = Eating("Robin");
        var satay = Recipe("Satay");

        var checkedPlan = Check(
            [Meal(0, satay, sam), Meal(1, satay, robin)],
            [satay],
            new() { [satay.Id] = [Line("peanut")] }
        );

        await Assert.That(checkedPlan[0].Blocked).IsTrue();
        await Assert.That(checkedPlan[1].Faults).IsEmpty();
    }

    [Test]
    public async Task An_avoided_food_is_a_warning_that_does_not_block()
    {
        var sam = Eating("Sam", Avoids("mushroom"));
        var risotto = Recipe("Risotto");

        var meal = Check(
                [Meal(0, risotto, sam)],
                [risotto],
                new() { [risotto.Id] = [Line("mushroom")] }
            )
            .Single();

        await Assert.That(meal.Faults.Single().Fault.Kind).IsEqualTo(NightFaultKind.Avoided);
        await Assert.That(meal.Faults.Single().Blocking).IsFalse();
        await Assert.That(meal.Blocked).IsFalse();
    }

    [Test]
    public async Task A_meal_over_the_budget_of_its_day_is_a_warning_and_another_day_has_none()
    {
        var sam = Eating("Sam");
        var roast = Recipe("Roast", 120);

        var checkedPlan = Check(
            [Meal(0, roast, sam), Meal(1, roast, sam)],
            [roast],
            budgets: new() { [Monday] = 45 }
        );

        var fault = checkedPlan[0].Faults.Single();
        await Assert.That(fault.Fault.Kind).IsEqualTo(NightFaultKind.OverTime);
        await Assert.That(fault.Fault.Minutes).IsEqualTo(120);
        await Assert.That(fault.Fault.BudgetMinutes).IsEqualTo(45);
        await Assert.That(fault.Blocking).IsFalse();
        await Assert.That(checkedPlan[1].Faults).IsEmpty();
    }

    [Test]
    public async Task A_recipe_refused_twice_by_an_eater_of_the_meal_is_a_warning()
    {
        var sam = Eating("Sam");
        var stew = Recipe("Stew");

        var meal = Check(
                [Meal(0, stew, sam)],
                [stew],
                verdicts: [new(stew.Id, sam.Id, "Sam", Verdict.Refused, Verdict.Refused)]
            )
            .Single();

        await Assert.That(meal.Faults.Single().Fault.Kind).IsEqualTo(NightFaultKind.RefusedTwice);
        await Assert.That(meal.Faults.Single().Blocking).IsFalse();
        await Assert.That(meal.Blocked).IsFalse();
    }

    [Test]
    public async Task Several_meals_are_answered_in_the_order_given_each_with_its_own_faults()
    {
        var sam = Eating("Sam", Allergy("peanut"), Avoids("mushroom"));
        var satay = Recipe("Satay", 90);
        var risotto = Recipe("Risotto");
        var fine = Recipe("Fine");

        var checkedPlan = Check(
            [Meal(2, risotto, sam), Meal(0, fine, sam), Meal(1, satay, sam)],
            [satay, risotto, fine],
            new() { [satay.Id] = [Line("peanut")], [risotto.Id] = [Line("mushroom")] },
            budgets: new() { [Monday.AddDays(1)] = 30 }
        );

        await Assert.That(checkedPlan.Select(m => m.Index)).IsEquivalentTo([0, 1, 2]);
        await Assert
            .That(checkedPlan.Select(m => m.Title))
            .IsEquivalentTo(["Risotto", "Fine", "Satay"]);
        await Assert
            .That(checkedPlan[2].Faults.Select(f => f.Fault.Kind))
            .IsEquivalentTo([NightFaultKind.Allergy, NightFaultKind.OverTime]);
        await Assert.That(checkedPlan[2].Blocked).IsTrue();
        await Assert.That(checkedPlan[0].Blocked).IsFalse();
        await Assert.That(checkedPlan[1].Faults).IsEmpty();
    }
}
