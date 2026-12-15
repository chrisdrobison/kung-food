using FluentResults;
using KungFood.Application.Eaters;
using KungFood.Application.Planning;
using KungFood.Application.Recipes;
using KungFood.Domain.Eaters;
using KungFood.Domain.Households;
using KungFood.Domain.Planning;
using KungFood.Integration.Tests.UseCases;
using KungFood.Kitchen;
using static KungFood.Integration.Tests.Planning.PlanningScenes;

namespace KungFood.Integration.Tests.Planning;

public class LockingAndLeftoversInAProposal
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private Task<Result<WeekProposal>> Propose(
        Caller who,
        DateOnly[] days,
        LockedPick[]? locked = null,
        int leftovers = 0,
        params ProposalNightInput[] nights
    ) =>
        App.Send<Result<WeekProposal>>(
            new ProposeWeek(who, Week, days, Day(0), [], nights, locked, leftovers)
        );

    private Task Keeps(Caller who, Guid eaterId, string food, FoodExclusionKind kind) =>
        App.Send<Result<Eater>>(new SetEaterFoods(who, eaterId, [new(food, kind)]));

    private Task<Result<WeekPlanView>> Accept(Caller who, params ProposalPick[] picks) =>
        App.Send<Result<WeekPlanView>>(new AcceptWeekProposal(who, Week, picks));

    [Test]
    public async Task A_kept_pick_stays_on_its_day_and_the_other_days_are_chosen_around_it()
    {
        var sam = await App.NewHouseholdAsync();
        var soup = await App.Recipe(sam, "Soup");
        foreach (var title in new[] { "Dal", "Chili", "Pie", "Stew", "Rice" })
            await App.Recipe(sam, title);

        var proposal = (
            await Propose(sam, [Day(1), Day(2), Day(3)], [new LockedPick(Day(2), soup.Id)])
        ).Value;

        await Assert.That(proposal.Days[1].Pick!.RecipeId).IsEqualTo(soup.Id);
        await Assert.That(proposal.Days[1].Locked).IsTrue();
        await Assert.That(proposal.Days[1].Alternates).IsEmpty();
        await Assert.That(proposal.Days[0].Pick!.RecipeId).IsNotEqualTo(soup.Id);
        await Assert.That(proposal.Days[2].Pick!.RecipeId).IsNotEqualTo(soup.Id);
        await Assert
            .That(proposal.Days.SelectMany(d => d.Alternates).Select(a => a.RecipeId))
            .DoesNotContain(soup.Id);
    }

    [Test]
    public async Task A_kept_pick_that_breaks_the_rules_of_its_night_refuses_the_proposal_naming_the_fault()
    {
        var sam = await App.NewHouseholdAsync();
        var robin = await App.Eater(sam, "Robin");
        await Keeps(sam, robin.Id, "peanut", FoodExclusionKind.Allergy);
        var satay = await App.Recipe(sam, "Satay", "1/2 cup peanuts");
        await App.Recipe(sam, "Dal");

        var refused = await Propose(sam, [Day(1), Day(2)], [new LockedPick(Day(1), satay.Id)]);
        var forSam = await Propose(
            sam,
            [Day(1), Day(2)],
            [new LockedPick(Day(1), satay.Id)],
            0,
            new ProposalNightInput(Day(1), [sam.AccountId])
        );

        var meal = ((LockedPicksRefused)refused.Errors[0]).Meals.Single();
        await Assert.That(meal.Title).IsEqualTo("Satay");
        await Assert.That(meal.Meal.Day).IsEqualTo(Day(1));
        await Assert.That(meal.Faults.Single().Fault.Kind).IsEqualTo(NightFaultKind.Allergy);
        await Assert.That(meal.Faults.Single().Fault.EaterName).IsEqualTo("Robin");
        await Assert.That(forSam.IsSuccess).IsTrue();
    }

    [Test]
    public async Task A_kept_pick_is_refused_when_its_day_is_not_asked_for_or_named_twice_or_its_recipe_is_unknown_or_repeated_or_planned()
    {
        var sam = await App.NewHouseholdAsync();
        var dal = await App.Recipe(sam, "Dal");
        var chili = await App.Recipe(sam, "Chili");
        var planned = await App.Recipe(sam, "Planned");
        await App.Plan(sam, planned, Day(4));

        var elsewhere = await Propose(sam, [Day(1)], [new LockedPick(Day(2), dal.Id)]);
        var sameDay = await Propose(
            sam,
            [Day(1)],
            [new LockedPick(Day(1), dal.Id), new LockedPick(Day(1), chili.Id)]
        );
        var sameRecipe = await Propose(
            sam,
            [Day(1), Day(2)],
            [new LockedPick(Day(1), dal.Id), new LockedPick(Day(2), dal.Id)]
        );
        var unknown = await Propose(sam, [Day(1)], [new LockedPick(Day(1), Guid.NewGuid())]);
        var alreadyPlanned = await Propose(sam, [Day(1)], [new LockedPick(Day(1), planned.Id)]);

        await Assert.That(elsewhere.HasError<ProposalDaysInvalid>()).IsTrue();
        await Assert.That(sameDay.HasError<ProposalDaysInvalid>()).IsTrue();
        await Assert
            .That(((ProposalPicksInvalid)sameRecipe.Errors[0]).Problem)
            .IsEqualTo(ProposalPicksProblem.RecipeRepeated);
        await Assert.That(unknown.HasError<NoSuchRecipe>()).IsTrue();
        await Assert
            .That(((ProposalPicksInvalid)alreadyPlanned.Errors[0]).Problem)
            .IsEqualTo(ProposalPicksProblem.RecipeRepeated);
    }

    [Test]
    public async Task Leftovers_nights_come_back_as_a_night_of_an_earlier_pick_which_is_cooked_for_two()
    {
        var sam = await App.NewHouseholdAsync();
        foreach (var title in new[] { "Dal", "Chili", "Pie", "Stew", "Rice", "Soup" })
            await App.Recipe(sam, title);

        var proposal = (await Propose(sam, [Day(1), Day(2), Day(3), Day(4)], null, 1)).Value;

        var night = proposal.Days.Single(d => d.Leftovers is not null);
        var source = proposal.Days.Single(d => d.Day == night.Leftovers!.SourceDay);
        await Assert.That(night.Pick).IsNull();
        await Assert.That(night.Leftovers!.RecipeId).IsEqualTo(source.Pick!.RecipeId);
        await Assert.That(night.Eaters).IsNotEmpty();
        await Assert.That(source.Scale).IsEqualTo(2);
    }

    [Test]
    public async Task A_number_of_leftovers_nights_below_none_or_without_a_night_to_cook_on_is_refused()
    {
        var sam = await App.NewHouseholdAsync();
        await App.Recipe(sam, "Dal");

        var negative = await Propose(sam, [Day(1), Day(2)], null, -1);
        var all = await Propose(sam, [Day(1), Day(2)], null, 2);
        var fits = await Propose(sam, [Day(1), Day(2)], null, 1);

        await Assert.That(negative.HasError<ProposalLeftoversInvalid>()).IsTrue();
        await Assert.That(((ProposalLeftoversInvalid)all.Errors[0]).Max).IsEqualTo(1);
        await Assert.That(fits.IsSuccess).IsTrue();
    }

    [Test]
    public async Task Accepting_a_leftovers_pick_adds_leftovers_after_the_recipe_meal_it_is_of_with_its_own_eaters()
    {
        var sam = await App.NewHouseholdAsync();
        var robin = await App.Eater(sam, "Robin");
        var dal = await App.Recipe(sam, "Dal");
        var chili = await App.Recipe(sam, "Chili");

        var accepted = await Accept(
            sam,
            new ProposalPick(Day(3), dal.Id, null, [robin.Id], null, true),
            new ProposalPick(Day(1), dal.Id, "2"),
            new ProposalPick(Day(2), chili.Id)
        );

        var week = accepted.Value;
        var source = week.MealOn(Day(1), 0);
        var leftovers = week.MealOn(Day(3), 0);
        await Assert.That(source.Meal.Scale).IsEqualTo(new Rational(2));
        await Assert.That(leftovers.Meal.Kind).IsEqualTo(PlannedMealKind.Leftovers);
        await Assert.That(leftovers.Meal.LeftoversOf).IsEqualTo(source.Meal.Id);
        await Assert.That(leftovers.EaterIds).IsEquivalentTo([robin.Id]);
        await Assert.That(leftovers.Title).IsEqualTo("Dal");
        await Assert.That(week.Meals.Count).IsEqualTo(3);
    }

    [Test]
    public async Task A_leftovers_pick_may_be_of_a_recipe_meal_the_week_already_holds()
    {
        var sam = await App.NewHouseholdAsync();
        var dal = await App.Recipe(sam, "Dal");
        var planned = await App.Plan(sam, dal, Day(1));

        var accepted = await Accept(sam, new ProposalPick(Day(2), dal.Id, Leftovers: true));

        await Assert.That(accepted.IsSuccess).IsTrue();
        await Assert
            .That(accepted.Value.MealOn(Day(2), 0).Meal.LeftoversOf)
            .IsEqualTo(planned.Value.MealOn(Day(1), 0).Meal.Id);
    }

    [Test]
    public async Task A_leftovers_pick_with_no_recipe_meal_before_it_is_refused_and_adds_nothing()
    {
        var sam = await App.NewHouseholdAsync();
        var dal = await App.Recipe(sam, "Dal");
        var chili = await App.Recipe(sam, "Chili");

        var none = await Accept(
            sam,
            new ProposalPick(Day(1), chili.Id),
            new ProposalPick(Day(2), dal.Id, Leftovers: true)
        );
        var before = await Accept(
            sam,
            new ProposalPick(Day(2), dal.Id, Leftovers: true),
            new ProposalPick(Day(3), dal.Id)
        );

        await Assert
            .That(((ProposalPicksRefused)none.Errors[0]).Refusals.Single().Index)
            .IsEqualTo(1);
        await Assert.That(none.HasError<NoSuchPlannedMeal>()).IsTrue();
        await Assert.That(before.HasError<LeftoversBeforeSource>()).IsTrue();
        await Assert.That((await App.Read(sam)).Meals).IsEmpty();
    }

    [Test]
    public async Task Leftovers_for_an_eater_allergic_to_a_food_of_the_recipe_they_are_of_are_refused_and_nothing_is_added()
    {
        var sam = await App.NewHouseholdAsync();
        var robin = await App.Eater(sam, "Robin");
        await Keeps(sam, robin.Id, "peanut", FoodExclusionKind.Allergy);
        var satay = await App.Recipe(sam, "Satay", "1/2 cup peanuts");

        var accepted = await Accept(
            sam,
            new ProposalPick(Day(1), satay.Id, "2", [sam.AccountId]),
            new ProposalPick(Day(3), satay.Id, null, [robin.Id], null, true)
        );

        var refusal = ((ProposalPicksRefused)accepted.Errors[0]).Refusals.Single();
        await Assert.That(refusal.Index).IsEqualTo(1);
        var meal = ((PickHasAllergyConflict)refusal.Error).Meal;
        await Assert.That(meal.Title).IsEqualTo("Satay");
        await Assert.That(meal.Faults.Single().Fault.EaterName).IsEqualTo("Robin");
        await Assert.That((await App.Read(sam)).Meals).IsEmpty();
    }
}
