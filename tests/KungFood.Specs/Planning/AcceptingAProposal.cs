using FluentResults;
using KungFood.Application.Planning;
using KungFood.Application.Recipes;
using KungFood.Domain.Planning;
using KungFood.Kitchen;
using KungFood.Specs.Eaters;
using KungFood.Specs.Households;
using static KungFood.Specs.Planning.PlanningScenes;
using Scenes = KungFood.Specs.CookLog.CookLogScenes;

namespace KungFood.Specs.Planning;

public class AcceptingAProposal
{
    private static Task<Result<WeekPlanView>> Accept(
        SpecSystem system,
        SignedUpAccount who,
        params (DateOnly Day, Guid RecipeId)[] picks
    ) =>
        system.Send<Result<WeekPlanView>>(
            new AcceptWeekProposal(
                who.Caller,
                Week,
                [.. picks.Select(p => new ProposalPick(p.Day, p.RecipeId))]
            )
        );

    [Test]
    public async Task Each_pick_becomes_a_recipe_meal_at_the_end_of_its_day_at_scale_one_for_everyone_with_no_note()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var robin = await Scenes.AddEater(system, sam, "Robin");
        var dal = await MakeRecipe(system, sam, "Dal");
        var chili = await MakeRecipe(system, sam, "Chili");
        var soup = await MakeRecipe(system, sam, "Soup");
        await PlanEatingOut(system, sam, Day(1));

        var accepted = await Accept(
            system,
            sam,
            (Day(1), dal.Id),
            (Day(2), chili.Id),
            (Day(1), soup.Id)
        );

        var week = accepted.Value;
        await Assert.That(TitlesOn(week, Day(1))).IsEquivalentTo(["Eating out", "Dal", "Soup"]);
        await Assert.That(TitlesOn(week, Day(2))).IsEquivalentTo(["Chili"]);
        await Assert.That(PositionsOn(week, Day(1))).IsEquivalentTo([0, 1, 2]);
        var added = MealOn(week, Day(1), 1);
        await Assert.That(added.Meal.Kind).IsEqualTo(PlannedMealKind.Recipe);
        await Assert.That(added.Meal.RecipeId).IsEqualTo(dal.Id);
        await Assert.That(added.Meal.Scale).IsEqualTo(Rational.One);
        await Assert.That(added.Meal.Note).IsNull();
        await Assert.That(added.Everyone).IsTrue();
        await Assert.That(added.EaterIds).IsEquivalentTo([sam.AccountId, robin.Id]);
        await Assert.That((await Read(system, sam)).Meals.Count).IsEqualTo(4);
    }

    [Test]
    public async Task One_pick_that_cannot_be_added_adds_none()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var dal = await MakeRecipe(system, sam, "Dal");

        var accepted = await Accept(system, sam, (Day(1), dal.Id), (Day(2), Guid.NewGuid()));

        await Assert.That(accepted.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That((await Read(system, sam)).Meals).IsEmpty();
    }

    [Test]
    public async Task A_day_that_would_hold_too_many_meals_refuses_the_whole_change()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var dal = await MakeRecipe(system, sam, "Dal");
        var chili = await MakeRecipe(system, sam, "Chili");
        for (var i = 0; i < WeekPlanRules.MaxMealsPerDay; i++)
            await PlanEatingOut(system, sam, Day(2));

        var accepted = await Accept(system, sam, (Day(1), dal.Id), (Day(2), chili.Id));

        await Assert.That(accepted.HasError<PlanDayFull>()).IsTrue();
        await Assert
            .That((await Read(system, sam)).Meals.Count(m => m.Meal.Day == Day(1)))
            .IsEqualTo(0);
    }

    [Test]
    public async Task No_pick_a_recipe_twice_or_a_day_outside_the_week_is_refused()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var dal = await MakeRecipe(system, sam, "Dal");

        var none = await Accept(system, sam);
        var twice = await Accept(system, sam, (Day(1), dal.Id), (Day(2), dal.Id));
        var outside = await Accept(system, sam, (Day(7), dal.Id));
        var tuesday = await system.Send<Result<WeekPlanView>>(
            new AcceptWeekProposal(sam.Caller, Day(1), [new ProposalPick(Day(1), dal.Id)])
        );

        await Assert.That(none.Errors[0]).IsTypeOf<ProposalPicksInvalid>();
        await Assert
            .That(((ProposalPicksInvalid)none.Errors[0]).Problem)
            .IsEqualTo(ProposalPicksProblem.Empty);
        await Assert
            .That(((ProposalPicksInvalid)twice.Errors[0]).Problem)
            .IsEqualTo(ProposalPicksProblem.RecipeRepeated);
        await Assert.That(outside.HasError<PlannedPlaceInvalid>()).IsTrue();
        await Assert.That(tuesday.HasError<WeekInvalid>()).IsTrue();
        await Assert.That((await Read(system, sam)).Meals).IsEmpty();
    }

    [Test]
    public async Task Picks_need_not_have_come_from_a_proposal_and_a_recipe_already_planned_may_be_added()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var dal = await MakeRecipe(system, sam, "Dal");
        await PlanRecipe(system, sam, dal, Day(1));

        var accepted = await Accept(system, sam, (Day(3), dal.Id));

        await Assert.That(accepted.IsSuccess).IsTrue();
        await Assert.That(accepted.Value.Meals.Count).IsEqualTo(2);
    }

    [Test]
    public async Task Another_households_recipe_cannot_be_added()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");
        var theirs = await MakeRecipe(system, alex, "Theirs");

        var accepted = await Accept(system, sam, (Day(1), theirs.Id));

        await Assert.That(accepted.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That((await Read(system, sam)).Meals).IsEmpty();
    }
}
