using FluentResults;
using KungFood.Application.Planning;
using KungFood.Application.Recipes;
using KungFood.Domain.Households;
using KungFood.Domain.Planning;
using KungFood.Integration.Tests.UseCases;
using KungFood.Kitchen;
using TUnit.Assertions.Enums;
using static KungFood.Integration.Tests.Planning.PlanningScenes;

namespace KungFood.Integration.Tests.Planning;

public class AcceptingAProposal
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private Task<Result<WeekPlanView>> Accept(Caller who, params ProposalPick[] picks) =>
        App.Send<Result<WeekPlanView>>(new AcceptWeekProposal(who, Week, picks));

    private static IReadOnlyList<ProposalPickRefusal> GetRefusals(Result<WeekPlanView> result) =>
        ((ProposalPicksRefused)result.Errors[0]).Refusals;

    [Test]
    public async Task Each_pick_becomes_a_recipe_meal_at_the_end_of_its_day_at_scale_one_for_everyone_with_no_note()
    {
        var sam = await App.CreateHouseholdAsync();
        var robin = await App.AddEaterAsync(sam, "Robin");
        var dal = await App.CreateRecipeAsync(sam, "Dal");
        var chili = await App.CreateRecipeAsync(sam, "Chili");
        var soup = await App.CreateRecipeAsync(sam, "Soup");
        await App.PlanEatingOut(sam, GetDay(1));

        var accepted = await Accept(
            sam,
            new ProposalPick(GetDay(1), dal.Id),
            new ProposalPick(GetDay(2), chili.Id),
            new ProposalPick(GetDay(1), soup.Id)
        );

        var week = accepted.Value;
        await Assert
            .That(week.GetTitlesOn(GetDay(1)))
            .IsEquivalentTo(["Eating out", "Dal", "Soup"], CollectionOrdering.Matching);
        await Assert.That(week.GetTitlesOn(GetDay(2))).IsEquivalentTo(["Chili"]);
        await Assert.That(week.GetPositionsOn(GetDay(1))).IsEquivalentTo([0, 1, 2]);
        var added = week.GetMealOn(GetDay(1), 1);
        await Assert.That(added.Meal.Kind).IsEqualTo(PlannedMealKind.Recipe);
        await Assert.That(added.Meal.RecipeId).IsEqualTo(dal.Id);
        await Assert.That(added.Meal.Scale).IsEqualTo(Rational.One);
        await Assert.That(added.Meal.Note).IsNull();
        await Assert.That(added.Everyone).IsTrue();
        await Assert.That(added.EaterIds).Contains(sam.AccountId).And.Contains(robin.Id);
        await Assert.That((await App.Read(sam)).Meals.Count).IsEqualTo(4);
    }

    [Test]
    public async Task A_pick_carries_its_scale_eaters_and_note_and_the_others_keep_the_defaults()
    {
        var sam = await App.CreateHouseholdAsync();
        var robin = await App.AddEaterAsync(sam, "Robin");
        var dal = await App.CreateRecipeAsync(sam, "Dal");
        var chili = await App.CreateRecipeAsync(sam, "Chili");
        var soup = await App.CreateRecipeAsync(sam, "Soup");

        var accepted = await Accept(
            sam,
            new ProposalPick(GetDay(1), dal.Id, "3/2", [robin.Id], "  for the guests "),
            new ProposalPick(GetDay(2), chili.Id, "0.5"),
            new ProposalPick(GetDay(3), soup.Id)
        );

        var week = accepted.Value;
        var first = week.GetMealOn(GetDay(1), 0);
        await Assert.That(first.Meal.Scale).IsEqualTo(new Rational(3, 2));
        await Assert.That(first.EaterIds).IsEquivalentTo([robin.Id]);
        await Assert.That(first.Meal.Note).IsEqualTo("for the guests");
        await Assert.That(week.GetMealOn(GetDay(2), 0).Meal.Scale).IsEqualTo(new Rational(1, 2));
        var plain = week.GetMealOn(GetDay(3), 0);
        await Assert.That(plain.Meal.Scale).IsEqualTo(Rational.One);
        await Assert.That(plain.Everyone).IsTrue();
        await Assert.That(plain.Meal.Note).IsNull();
    }

    [Test]
    public async Task One_pick_that_cannot_be_added_adds_none()
    {
        var sam = await App.CreateHouseholdAsync();
        var dal = await App.CreateRecipeAsync(sam, "Dal");

        var accepted = await Accept(
            sam,
            new ProposalPick(GetDay(1), dal.Id),
            new ProposalPick(GetDay(2), Guid.NewGuid())
        );

        await Assert.That(accepted.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That((await App.Read(sam)).Meals).IsEmpty();
    }

    [Test]
    public async Task Every_pick_that_cannot_be_added_is_named_with_its_reason_and_none_is_added()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        var theirs = await App.CreateRecipeAsync(alex, "Theirs");
        var dal = await App.CreateRecipeAsync(sam, "Dal");
        var chili = await App.CreateRecipeAsync(sam, "Chili");
        var soup = await App.CreateRecipeAsync(sam, "Soup");
        var pie = await App.CreateRecipeAsync(sam, "Pie");
        var stew = await App.CreateRecipeAsync(sam, "Stew");
        var rice = await App.CreateRecipeAsync(sam, "Rice");
        var bread = await App.CreateRecipeAsync(sam, "Bread");

        var accepted = await Accept(
            sam,
            new ProposalPick(GetDay(1), dal.Id),
            new ProposalPick(GetDay(1), theirs.Id),
            new ProposalPick(GetDay(2), chili.Id, "lots"),
            new ProposalPick(GetDay(3), soup.Id, "0"),
            new ProposalPick(GetDay(4), pie.Id, null, [Guid.NewGuid()]),
            new ProposalPick(GetDay(5), stew.Id, null, null, new string('x', 201)),
            new ProposalPick(GetDay(7), rice.Id),
            new ProposalPick(GetDay(6), bread.Id)
        );

        var refusals = GetRefusals(accepted);
        await Assert
            .That(refusals.Select(r => r.Index))
            .IsEquivalentTo([1, 2, 3, 4, 5, 6], CollectionOrdering.Matching);
        await Assert.That(refusals[0].Error).IsTypeOf<NoSuchRecipe>();
        await Assert.That(refusals[1].Error).IsTypeOf<PlannedMealScaleInvalid>();
        await Assert.That(refusals[2].Error).IsTypeOf<PlannedMealScaleInvalid>();
        await Assert.That(refusals[3].Error).IsTypeOf<PlannedMealEatersInvalid>();
        await Assert.That(refusals[4].Error).IsTypeOf<PlannedMealNoteTooLong>();
        await Assert.That(refusals[5].Error).IsTypeOf<PlannedPlaceInvalid>();
        await Assert.That(accepted.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That((await App.Read(sam)).Meals).IsEmpty();
    }

    [Test]
    public async Task A_day_that_would_hold_too_many_meals_refuses_the_whole_change_and_names_the_pick()
    {
        var sam = await App.CreateHouseholdAsync();
        var dal = await App.CreateRecipeAsync(sam, "Dal");
        var chili = await App.CreateRecipeAsync(sam, "Chili");
        for (var i = 0; i < WeekPlanRules.MaxMealsPerDay; i++)
            await App.PlanEatingOut(sam, GetDay(2));

        var accepted = await Accept(
            sam,
            new ProposalPick(GetDay(1), dal.Id),
            new ProposalPick(GetDay(2), chili.Id)
        );

        var refused = GetRefusals(accepted).Single();
        await Assert.That(refused.Index).IsEqualTo(1);
        await Assert.That(refused.Error).IsTypeOf<PlanDayFull>();
        await Assert.That(accepted.HasError<PlanDayFull>()).IsTrue();
        await Assert
            .That((await App.Read(sam)).Meals.Count(m => m.Meal.Day == GetDay(1)))
            .IsEqualTo(0);
    }

    [Test]
    public async Task No_pick_a_recipe_twice_or_too_many_is_refused_and_so_is_a_day_outside_the_week_or_a_week_not_a_Monday()
    {
        var sam = await App.CreateHouseholdAsync();
        var dal = await App.CreateRecipeAsync(sam, "Dal");
        var chili = await App.CreateRecipeAsync(sam, "Chili");
        var soup = await App.CreateRecipeAsync(sam, "Soup");

        var none = await Accept(sam);
        var twice = await Accept(
            sam,
            new ProposalPick(GetDay(1), dal.Id),
            new ProposalPick(GetDay(2), dal.Id)
        );
        var outside = await Accept(sam, new ProposalPick(GetDay(7), dal.Id));
        var tuesday = await App.Send<Result<WeekPlanView>>(
            new AcceptWeekProposal(sam, GetDay(1), [new ProposalPick(GetDay(1), dal.Id)])
        );
        var tooMany = await App.Send<Result<WeekPlanView>>(
            new AcceptWeekProposal(
                sam,
                Week,
                [
                    new ProposalPick(GetDay(1), dal.Id),
                    new ProposalPick(GetDay(2), chili.Id),
                    new ProposalPick(GetDay(3), soup.Id),
                ],
                2
            )
        );
        var fits = await App.Send<Result<WeekPlanView>>(
            new AcceptWeekProposal(
                sam,
                Week,
                [new ProposalPick(GetDay(1), dal.Id), new ProposalPick(GetDay(2), chili.Id)],
                2
            )
        );

        await Assert
            .That(((ProposalPicksInvalid)none.Errors[0]).Problem)
            .IsEqualTo(ProposalPicksProblem.Empty);
        await Assert
            .That(((ProposalPicksInvalid)twice.Errors[0]).Problem)
            .IsEqualTo(ProposalPicksProblem.RecipeRepeated);
        await Assert
            .That(((ProposalPicksInvalid)tooMany.Errors[0]).Problem)
            .IsEqualTo(ProposalPicksProblem.TooMany);
        await Assert.That(outside.HasError<PlannedPlaceInvalid>()).IsTrue();
        await Assert.That(tuesday.HasError<WeekInvalid>()).IsTrue();
        await Assert.That(fits.IsSuccess).IsTrue();
        await Assert.That((await App.Read(sam)).Meals.Count).IsEqualTo(2);
    }

    [Test]
    public async Task Picks_need_not_have_come_from_a_proposal_and_a_recipe_already_planned_may_be_added()
    {
        var sam = await App.CreateHouseholdAsync();
        var dal = await App.CreateRecipeAsync(sam, "Dal");
        await App.Plan(sam, dal, GetDay(1));

        var accepted = await Accept(sam, new ProposalPick(GetDay(3), dal.Id));

        await Assert.That(accepted.IsSuccess).IsTrue();
        await Assert.That(accepted.Value.Meals.Count).IsEqualTo(2);
    }

    [Test]
    public async Task Another_households_recipe_cannot_be_added()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        var theirs = await App.CreateRecipeAsync(alex, "Theirs");

        var accepted = await Accept(sam, new ProposalPick(GetDay(1), theirs.Id));

        await Assert.That(accepted.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That((await App.Read(sam)).Meals).IsEmpty();
    }
}
