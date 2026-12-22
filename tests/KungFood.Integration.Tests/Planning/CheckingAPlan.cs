using FluentResults;
using KungFood.Application.Eaters;
using KungFood.Application.Planning;
using KungFood.Application.Recipes;
using KungFood.Domain.CookLog;
using KungFood.Domain.Eaters;
using KungFood.Domain.Households;
using KungFood.Domain.Planning;
using KungFood.Integration.Tests.UseCases;
using static KungFood.Integration.Tests.CookLog.CookLogScenes;
using static KungFood.Integration.Tests.Planning.PlanningScenes;

namespace KungFood.Integration.Tests.Planning;

public class CheckingAPlan
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private Task SetExcludedFoodAsync(
        Caller who,
        Guid eaterId,
        string food,
        FoodExclusionKind kind
    ) => App.Send<Result<Eater>>(new SetEaterFoods(who, eaterId, [new(food, kind)]));

    private Task<Result<WeekPlanView>> Accept(Caller who, params ProposalPick[] picks) =>
        App.Send<Result<WeekPlanView>>(new AcceptWeekProposal(who, Week, picks));

    private Task<Result<IReadOnlyList<CheckedMeal>>> Check(
        Caller who,
        ProposalPick[] picks,
        params PlanDayBudget[] budgets
    ) => App.Send<Result<IReadOnlyList<CheckedMeal>>>(new CheckMealPicks(who, picks, budgets));

    [Test]
    public async Task Accepting_picks_with_an_allergy_for_an_eater_of_the_meal_is_refused_naming_each_meal_and_adds_nothing()
    {
        var sam = await App.CreateHouseholdAsync();
        var robin = await App.AddEaterAsync(sam, "Robin");
        await SetExcludedFoodAsync(sam, robin.Id, "peanut", FoodExclusionKind.Allergy);
        var satay = await App.CreateRecipeAsync(sam, "Satay", "1/2 cup peanuts");
        var noodles = await App.CreateRecipeAsync(
            sam,
            "Noodles",
            "1 lb noodles",
            "1/4 cup peanuts"
        );
        var dal = await App.CreateRecipeAsync(sam, "Dal", "1 cup lentils");

        var accepted = await Accept(
            sam,
            new ProposalPick(GetDay(1), satay.Id),
            new ProposalPick(GetDay(2), dal.Id),
            new ProposalPick(GetDay(3), noodles.Id, null, [sam.AccountId, robin.Id])
        );

        await Assert.That(accepted.IsFailed).IsTrue();
        var refused = ((ProposalPicksRefused)accepted.Errors[0]).Refusals;
        await Assert.That(refused.Select(r => r.Index)).IsEquivalentTo([0, 2]);
        var meal = ((PickHasAllergyConflict)refused[0].Error).Meal;
        await Assert.That(meal.Title).IsEqualTo("Satay");
        var fault = meal.Faults.Single().Fault;
        await Assert.That(fault.EaterId).IsEqualTo(robin.Id);
        await Assert.That(fault.EaterName).IsEqualTo("Robin");
        await Assert.That(fault.FoodName).IsEqualTo("Peanut");
        await Assert.That((await App.Read(sam)).Meals).IsEmpty();
    }

    [Test]
    public async Task The_same_recipe_for_other_eaters_is_added()
    {
        var sam = await App.CreateHouseholdAsync();
        var robin = await App.AddEaterAsync(sam, "Robin");
        await SetExcludedFoodAsync(sam, robin.Id, "peanut", FoodExclusionKind.Allergy);
        var satay = await App.CreateRecipeAsync(sam, "Satay", "1/2 cup peanuts");

        var accepted = await Accept(
            sam,
            new ProposalPick(GetDay(1), satay.Id, null, [sam.AccountId])
        );

        await Assert.That(accepted.IsSuccess).IsTrue();
        await Assert.That(accepted.Value.GetTitlesOn(GetDay(1))).IsEquivalentTo(["Satay"]);
    }

    [Test]
    public async Task A_plan_with_only_warnings_is_added()
    {
        var sam = await App.CreateHouseholdAsync();
        var robin = await App.AddEaterAsync(sam, "Robin");
        await SetExcludedFoodAsync(sam, robin.Id, "mushroom", FoodExclusionKind.Avoids);
        var risotto = await App.CreateRecipeAsync(sam, "Risotto", "1 lb mushrooms");
        var stew = await App.CreateRecipeAsync(sam, "Stew");
        await App.RecordSuccessfullyAsync(
            sam,
            stew,
            CreateCookLogDraft(
                new DateOnly(2026, 11, 1),
                verdicts: CreateVerdictDraft(robin.Id, Verdict.Refused)
            )
        );
        await App.RecordSuccessfullyAsync(
            sam,
            stew,
            CreateCookLogDraft(
                new DateOnly(2026, 12, 5),
                verdicts: CreateVerdictDraft(robin.Id, Verdict.Refused)
            )
        );

        var accepted = await Accept(
            sam,
            new ProposalPick(GetDay(1), risotto.Id),
            new ProposalPick(GetDay(2), stew.Id)
        );

        await Assert.That(accepted.IsSuccess).IsTrue();
        await Assert.That((await App.Read(sam)).Meals.Count).IsEqualTo(2);
    }

    [Test]
    public async Task Checking_a_plan_answers_every_fault_of_every_meal_in_order_and_saves_nothing()
    {
        var sam = await App.CreateHouseholdAsync();
        var robin = await App.AddEaterAsync(sam, "Robin");
        await SetExcludedFoodAsync(sam, robin.Id, "peanut", FoodExclusionKind.Allergy);
        await SetExcludedFoodAsync(sam, sam.AccountId, "mushroom", FoodExclusionKind.Avoids);
        var satay = await App.CreateTimedRecipeAsync(sam, "Satay", 90, "1/2 cup peanuts");
        var risotto = await App.CreateTimedRecipeAsync(sam, "Risotto", 40, "1 lb mushrooms");
        var stew = await App.CreateTimedRecipeAsync(sam, "Stew", 20);
        await App.RecordSuccessfullyAsync(
            sam,
            stew,
            CreateCookLogDraft(
                new DateOnly(2026, 11, 1),
                verdicts: CreateVerdictDraft(robin.Id, Verdict.Refused)
            )
        );
        await App.RecordSuccessfullyAsync(
            sam,
            stew,
            CreateCookLogDraft(
                new DateOnly(2026, 12, 5),
                verdicts: CreateVerdictDraft(robin.Id, Verdict.Refused)
            )
        );

        var checkedPlan = (
            await Check(
                sam,
                [
                    new ProposalPick(GetDay(1), satay.Id),
                    new ProposalPick(GetDay(2), risotto.Id, null, [sam.AccountId]),
                    new ProposalPick(GetDay(3), stew.Id),
                ],
                new PlanDayBudget(GetDay(1), 60)
            )
        ).Value;

        await Assert
            .That(checkedPlan[0].Faults.Select(f => (f.Fault.Kind, f.Blocking)))
            .IsEquivalentTo([(NightFaultKind.Allergy, true), (NightFaultKind.OverTime, false)]);
        await Assert
            .That(checkedPlan[1].Faults.Single().Fault.Kind)
            .IsEqualTo(NightFaultKind.Avoided);
        await Assert.That(checkedPlan[1].Faults.Single().Fault.FoodName).IsEqualTo("Mushroom");
        await Assert
            .That(checkedPlan[2].Faults.Select(f => f.Fault.Kind))
            .IsEquivalentTo([NightFaultKind.RefusedTwice]);
        await Assert.That((await App.Read(sam)).Meals).IsEmpty();
    }

    [Test]
    public async Task Checking_a_plan_with_a_recipe_the_household_lacks_or_a_limit_out_of_range_is_refused()
    {
        var sam = await App.CreateHouseholdAsync();
        var dal = await App.CreateRecipeAsync(sam, "Dal");

        var unknown = await Check(sam, [new ProposalPick(GetDay(1), Guid.NewGuid())]);
        var limit = await Check(
            sam,
            [new ProposalPick(GetDay(1), dal.Id)],
            new PlanDayBudget(GetDay(1), 4)
        );

        await Assert.That(unknown.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(limit.HasError<ProposalBudgetInvalid>()).IsTrue();
    }

    [Test]
    public async Task Adding_or_changing_a_meal_by_hand_for_an_allergic_eater_is_still_allowed_and_shows_its_warning()
    {
        var sam = await App.CreateHouseholdAsync();
        var robin = await App.AddEaterAsync(sam, "Robin");
        await SetExcludedFoodAsync(sam, robin.Id, "peanut", FoodExclusionKind.Allergy);
        var satay = await App.CreateRecipeAsync(sam, "Satay", "1/2 cup peanuts");
        var added = await App.Plan(sam, satay, GetDay(1), eaters: [sam.AccountId]);
        var mealId = added.Value.GetMealOn(GetDay(1), 0).Meal.Id;

        var changed = await App.Change(sam, mealId, null, null, [sam.AccountId, robin.Id], null);
        var other = await App.Plan(sam, satay, GetDay(2), eaters: [robin.Id]);

        await Assert.That(changed.IsSuccess).IsTrue();
        await Assert
            .That(changed.Value.GetMealOn(GetDay(1), 0).FoodConflicts.Single().Kind)
            .IsEqualTo(FoodExclusionKind.Allergy);
        await Assert.That(other.IsSuccess).IsTrue();
        await Assert.That(other.Value.Meals.Count).IsEqualTo(2);
    }

    [Test]
    public async Task Accepting_a_recipe_that_links_to_a_recipe_with_an_allergy_is_refused_and_adds_nothing()
    {
        var sam = await App.CreateHouseholdAsync();
        await SetExcludedFoodAsync(sam, sam.AccountId, "peanut", FoodExclusionKind.Allergy);
        var sauce = await App.CreateRecipeAsync(sam, "Peanut sauce", "1/2 cup peanuts");
        var satay = await App.CreateLinkingRecipeAsync(sam, "Satay", "1 cup dipping sauce", sauce);

        var accepted = await Accept(sam, new ProposalPick(GetDay(1), satay.Id));

        await Assert.That(accepted.IsFailed).IsTrue();
        var refused = ((ProposalPicksRefused)accepted.Errors[0]).Refusals.Single();
        var meal = ((PickHasAllergyConflict)refused.Error).Meal;
        await Assert.That(meal.Faults.Single().Fault.FoodName).IsEqualTo("Peanut");
        await Assert.That((await App.Read(sam)).Meals).IsEmpty();
    }
}
