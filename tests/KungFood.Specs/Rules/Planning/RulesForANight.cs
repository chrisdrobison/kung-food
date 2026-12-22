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

    private static Eater CreateEater(string name, params EaterFoodExclusion[] foods) =>
        new(Guid.NewGuid(), name, null, []) { FoodExclusions = foods };

    private static EaterFoodExclusion CreateAllergy(string food) =>
        new(food, FoodExclusionKind.Allergy);

    private static EaterFoodExclusion CreateAvoidedFood(string food) =>
        new(food, FoodExclusionKind.Avoids);

    private static LineFood CreateLine(string food) =>
        new(Guid.NewGuid(), new Food(food, food, [], FoodCategory.Vegetable, FoodAisle.Produce));

    private static ProposalVerdict CreateVerdict(
        Eater eater,
        Verdict latest,
        Verdict? before = null,
        Guid? recipe = null
    ) => new(recipe ?? RecipeId, eater.Id, eater.Name, latest, before);

    private static IReadOnlyList<NightFault> FindFaults(
        IReadOnlyList<Eater> eaters,
        int? budget = null,
        IReadOnlyList<LineFood>? foods = null,
        int? minutes = null,
        IReadOnlyList<ProposalVerdict>? verdicts = null
    ) => NightRules.FindFaults(eaters, budget, foods ?? [], minutes, verdicts ?? []);

    private static string[] GetFaultKinds(IReadOnlyList<NightFault> faults) =>
        [.. faults.Select(f => f.Kind.ToString())];

    [Test]
    public async Task A_recipe_with_no_fault_passes()
    {
        var faults = FindFaults(
            [CreateEater("Sam", CreateAllergy("peanut"))],
            30,
            [CreateLine("apple")],
            20
        );

        await Assert.That(faults).IsEmpty();
    }

    [Test]
    public async Task An_allergy_names_the_eater_and_the_food()
    {
        var sam = CreateEater("Sam", CreateAllergy("peanut"));

        var faults = FindFaults([sam], foods: [CreateLine("peanut")]);

        var fault = faults.Single();
        await Assert.That(fault.Kind).IsEqualTo(NightFaultKind.Allergy);
        await Assert.That(fault.EaterId).IsEqualTo(sam.Id);
        await Assert.That(fault.EaterName).IsEqualTo("Sam");
        await Assert.That(fault.FoodName).IsEqualTo("peanut");
    }

    [Test]
    public async Task A_food_avoided_is_its_own_fault()
    {
        var faults = FindFaults(
            [CreateEater("Sam", CreateAvoidedFood("mushroom"))],
            foods: [CreateLine("mushroom")]
        );

        await Assert.That(faults.Single().Kind).IsEqualTo(NightFaultKind.Avoided);
        await Assert.That(faults.Single().FoodName).IsEqualTo("mushroom");
    }

    [Test]
    public async Task A_food_only_an_eater_who_is_not_eating_that_night_keeps_is_no_fault()
    {
        var faults = FindFaults(
            [CreateEater("Robin")],
            foods: [CreateLine("peanut")],
            verdicts: [CreateVerdict(CreateEater("Sam"), Verdict.Refused, Verdict.Refused)]
        );

        await Assert.That(faults).IsEmpty();
    }

    [Test]
    public async Task Over_the_budget_names_the_minutes_and_the_budget()
    {
        var faults = FindFaults([CreateEater("Sam")], 30, minutes: 31);

        var fault = faults.Single();
        await Assert.That(fault.Kind).IsEqualTo(NightFaultKind.OverTime);
        await Assert.That(fault.Minutes).IsEqualTo(31);
        await Assert.That(fault.BudgetMinutes).IsEqualTo(30);
    }

    [Test]
    public async Task Exactly_the_budget_passes_and_so_does_a_recipe_with_no_time()
    {
        await Assert.That(FindFaults([CreateEater("Sam")], 30, minutes: 30)).IsEmpty();
        await Assert.That(FindFaults([CreateEater("Sam")], 30, minutes: null)).IsEmpty();
    }

    [Test]
    public async Task With_no_budget_no_time_is_too_long()
    {
        await Assert.That(FindFaults([CreateEater("Sam")], null, minutes: 600)).IsEmpty();
    }

    [Test]
    public async Task Refused_at_both_of_the_two_latest_verdicts_by_an_eater_of_the_night_is_a_fault()
    {
        var sam = CreateEater("Sam");

        var faults = FindFaults(
            [sam],
            verdicts: [CreateVerdict(sam, Verdict.Refused, Verdict.Refused)]
        );

        var fault = faults.Single();
        await Assert.That(fault.Kind).IsEqualTo(NightFaultKind.RefusedTwice);
        await Assert.That(fault.EaterId).IsEqualTo(sam.Id);
        await Assert.That(fault.EaterName).IsEqualTo("Sam");
    }

    [Test]
    public async Task Refused_once_is_not_a_fault_and_nor_is_a_refusal_followed_by_better()
    {
        var sam = CreateEater("Sam");
        var robin = CreateEater("Robin");

        var faults = FindFaults(
            [sam, robin],
            verdicts:
            [
                CreateVerdict(sam, Verdict.Refused),
                CreateVerdict(robin, Verdict.Liked, Verdict.Refused),
            ]
        );

        await Assert.That(faults).IsEmpty();
    }

    [Test]
    public async Task A_refusal_before_the_latest_alone_is_not_a_fault()
    {
        var sam = CreateEater("Sam");

        var faults = FindFaults(
            [sam],
            verdicts: [CreateVerdict(sam, Verdict.Tolerated, Verdict.Refused)]
        );

        await Assert.That(faults).IsEmpty();
    }

    [Test]
    public async Task Faults_come_allergy_then_avoided_then_time_then_refused_twice()
    {
        var sam = CreateEater("Sam", CreateAllergy("peanut"), CreateAvoidedFood("mushroom"));
        var robin = CreateEater("Robin");

        var faults = FindFaults(
            [robin, sam],
            20,
            [CreateLine("mushroom"), CreateLine("peanut")],
            45,
            [CreateVerdict(robin, Verdict.Refused, Verdict.Refused)]
        );

        await Assert
            .That(GetFaultKinds(faults))
            .IsEquivalentTo(
                ["Allergy", "Avoided", "OverTime", "RefusedTwice"],
                CollectionOrdering.Matching
            );
    }

    [Test]
    public async Task Several_refusers_are_named_in_name_order()
    {
        var sam = CreateEater("sam");
        var ada = CreateEater("Ada");

        var faults = FindFaults(
            [sam, ada],
            verdicts:
            [
                CreateVerdict(sam, Verdict.Refused, Verdict.Refused),
                CreateVerdict(ada, Verdict.Refused, Verdict.Refused),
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
