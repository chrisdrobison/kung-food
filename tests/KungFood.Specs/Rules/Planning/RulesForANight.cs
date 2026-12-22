using KungFood.Domain.CookLog;
using KungFood.Domain.Eaters;
using KungFood.Domain.Foods;
using KungFood.Domain.Planning;
using KungFood.Domain.Recipes;
using TUnit.Assertions.Enums;

namespace KungFood.Specs.Rules.Planning;

public class RulesForANight
{
    private static readonly Guid RecipeId = Guid.NewGuid();

    private static Eater Eating(string name, params EaterFoodExclusion[] foods) =>
        new(Guid.NewGuid(), name, null, []) { FoodExclusions = foods };

    private static EaterFoodExclusion Allergy(string food) => new(food, FoodExclusionKind.Allergy);

    private static EaterFoodExclusion Avoids(string food) => new(food, FoodExclusionKind.Avoids);

    private static LineFood Line(string food) =>
        new(Guid.NewGuid(), new Food(food, food, [], FoodCategory.Vegetable, FoodAisle.Produce));

    private static ProposalVerdict Said(
        Eater eater,
        Verdict latest,
        Verdict? before = null,
        Guid? recipe = null
    ) => new(recipe ?? RecipeId, eater.Id, eater.Name, latest, before);

    private static IReadOnlyList<NightFault> Faults(
        IReadOnlyList<Eater> eaters,
        int? budget = null,
        IReadOnlyList<LineFood>? foods = null,
        int? minutes = null,
        IReadOnlyList<ProposalVerdict>? verdicts = null
    ) => NightRules.FindFaults(eaters, budget, foods ?? [], minutes, verdicts ?? []);

    private static string[] Kinds(IReadOnlyList<NightFault> faults) =>
        [.. faults.Select(f => f.Kind.ToString())];

    [Test]
    public async Task A_recipe_with_no_fault_passes()
    {
        var faults = Faults([Eating("Sam", Allergy("peanut"))], 30, [Line("apple")], 20);

        await Assert.That(faults).IsEmpty();
    }

    [Test]
    public async Task An_allergy_names_the_eater_and_the_food()
    {
        var sam = Eating("Sam", Allergy("peanut"));

        var faults = Faults([sam], foods: [Line("peanut")]);

        var fault = faults.Single();
        await Assert.That(fault.Kind).IsEqualTo(NightFaultKind.Allergy);
        await Assert.That(fault.EaterId).IsEqualTo(sam.Id);
        await Assert.That(fault.EaterName).IsEqualTo("Sam");
        await Assert.That(fault.FoodName).IsEqualTo("peanut");
    }

    [Test]
    public async Task A_food_avoided_is_its_own_fault()
    {
        var faults = Faults([Eating("Sam", Avoids("mushroom"))], foods: [Line("mushroom")]);

        await Assert.That(faults.Single().Kind).IsEqualTo(NightFaultKind.Avoided);
        await Assert.That(faults.Single().FoodName).IsEqualTo("mushroom");
    }

    [Test]
    public async Task A_food_only_an_eater_who_is_not_eating_that_night_keeps_is_no_fault()
    {
        var faults = Faults(
            [Eating("Robin")],
            foods: [Line("peanut")],
            verdicts: [Said(Eating("Sam"), Verdict.Refused, Verdict.Refused)]
        );

        await Assert.That(faults).IsEmpty();
    }

    [Test]
    public async Task Over_the_budget_names_the_minutes_and_the_budget()
    {
        var faults = Faults([Eating("Sam")], 30, minutes: 31);

        var fault = faults.Single();
        await Assert.That(fault.Kind).IsEqualTo(NightFaultKind.OverTime);
        await Assert.That(fault.Minutes).IsEqualTo(31);
        await Assert.That(fault.BudgetMinutes).IsEqualTo(30);
    }

    [Test]
    public async Task Exactly_the_budget_passes_and_so_does_a_recipe_with_no_time()
    {
        await Assert.That(Faults([Eating("Sam")], 30, minutes: 30)).IsEmpty();
        await Assert.That(Faults([Eating("Sam")], 30, minutes: null)).IsEmpty();
    }

    [Test]
    public async Task With_no_budget_no_time_is_too_long()
    {
        await Assert.That(Faults([Eating("Sam")], null, minutes: 600)).IsEmpty();
    }

    [Test]
    public async Task Refused_at_both_of_the_two_latest_verdicts_by_an_eater_of_the_night_is_a_fault()
    {
        var sam = Eating("Sam");

        var faults = Faults([sam], verdicts: [Said(sam, Verdict.Refused, Verdict.Refused)]);

        var fault = faults.Single();
        await Assert.That(fault.Kind).IsEqualTo(NightFaultKind.RefusedTwice);
        await Assert.That(fault.EaterId).IsEqualTo(sam.Id);
        await Assert.That(fault.EaterName).IsEqualTo("Sam");
    }

    [Test]
    public async Task Refused_once_is_not_a_fault_and_nor_is_a_refusal_followed_by_better()
    {
        var sam = Eating("Sam");
        var robin = Eating("Robin");

        var faults = Faults(
            [sam, robin],
            verdicts: [Said(sam, Verdict.Refused), Said(robin, Verdict.Liked, Verdict.Refused)]
        );

        await Assert.That(faults).IsEmpty();
    }

    [Test]
    public async Task A_refusal_before_the_latest_alone_is_not_a_fault()
    {
        var sam = Eating("Sam");

        var faults = Faults([sam], verdicts: [Said(sam, Verdict.Tolerated, Verdict.Refused)]);

        await Assert.That(faults).IsEmpty();
    }

    [Test]
    public async Task Faults_come_allergy_then_avoided_then_time_then_refused_twice()
    {
        var sam = Eating("Sam", Allergy("peanut"), Avoids("mushroom"));
        var robin = Eating("Robin");

        var faults = Faults(
            [robin, sam],
            20,
            [Line("mushroom"), Line("peanut")],
            45,
            [Said(robin, Verdict.Refused, Verdict.Refused)]
        );

        await Assert
            .That(Kinds(faults))
            .IsEquivalentTo(
                ["Allergy", "Avoided", "OverTime", "RefusedTwice"],
                CollectionOrdering.Matching
            );
    }

    [Test]
    public async Task Several_refusers_are_named_in_name_order()
    {
        var sam = Eating("sam");
        var ada = Eating("Ada");

        var faults = Faults(
            [sam, ada],
            verdicts:
            [
                Said(sam, Verdict.Refused, Verdict.Refused),
                Said(ada, Verdict.Refused, Verdict.Refused),
            ]
        );

        await Assert
            .That(faults.Select(f => f.EaterName!))
            .IsEquivalentTo(["Ada", "sam"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_budget_fits_from_5_to_600_minutes()
    {
        await Assert.That(NightRules.BudgetFits(4)).IsFalse();
        await Assert.That(NightRules.BudgetFits(5)).IsTrue();
        await Assert.That(NightRules.BudgetFits(600)).IsTrue();
        await Assert.That(NightRules.BudgetFits(601)).IsFalse();
    }
}
