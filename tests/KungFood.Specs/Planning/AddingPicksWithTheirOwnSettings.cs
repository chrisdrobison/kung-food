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

public class AddingPicksWithTheirOwnSettings
{
    private static Task<Result<WeekPlanView>> Accept(
        SpecSystem system,
        SignedUpAccount who,
        int max,
        params ProposalPick[] picks
    ) => system.Send<Result<WeekPlanView>>(new AcceptWeekProposal(who.Caller, Week, picks, max));

    private static IReadOnlyList<ProposalPickRefusal> Refusals(Result<WeekPlanView> result) =>
        ((ProposalPicksRefused)result.Errors[0]).Refusals;

    [Test]
    public async Task A_pick_carries_its_scale_eaters_and_note_and_the_others_keep_the_apps_defaults()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var robin = await Scenes.AddEater(system, sam, "Robin");
        var dal = await MakeRecipe(system, sam, "Dal");
        var chili = await MakeRecipe(system, sam, "Chili");
        var soup = await MakeRecipe(system, sam, "Soup");

        var accepted = await Accept(
            system,
            sam,
            WeekProposer.MaxPicks,
            new ProposalPick(Day(1), dal.Id, "3/2", [robin.Id], "  for the guests "),
            new ProposalPick(Day(2), chili.Id, "0.5"),
            new ProposalPick(Day(3), soup.Id)
        );

        var week = accepted.Value;
        var first = MealOn(week, Day(1), 0);
        await Assert.That(first.Meal.Scale).IsEqualTo(new Rational(3, 2));
        await Assert.That(first.EaterIds).IsEquivalentTo([robin.Id]);
        await Assert.That(first.Meal.Note).IsEqualTo("for the guests");
        await Assert.That(MealOn(week, Day(2), 0).Meal.Scale).IsEqualTo(new Rational(1, 2));
        var plain = MealOn(week, Day(3), 0);
        await Assert.That(plain.Meal.Scale).IsEqualTo(Rational.One);
        await Assert.That(plain.Everyone).IsTrue();
        await Assert.That(plain.Meal.Note).IsNull();
    }

    [Test]
    public async Task Every_pick_that_cannot_be_added_is_named_with_its_reason_and_none_is_added()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");
        var theirs = await MakeRecipe(system, alex, "Theirs");
        var dal = await MakeRecipe(system, sam, "Dal");
        var chili = await MakeRecipe(system, sam, "Chili");
        var soup = await MakeRecipe(system, sam, "Soup");
        var pie = await MakeRecipe(system, sam, "Pie");
        var stew = await MakeRecipe(system, sam, "Stew");
        var rice = await MakeRecipe(system, sam, "Rice");
        var bread = await MakeRecipe(system, sam, "Bread");

        var accepted = await Accept(
            system,
            sam,
            WeekProposer.MaxPicks,
            new ProposalPick(Day(1), dal.Id),
            new ProposalPick(Day(1), theirs.Id),
            new ProposalPick(Day(2), chili.Id, "lots"),
            new ProposalPick(Day(3), soup.Id, "0"),
            new ProposalPick(Day(4), pie.Id, null, [Guid.NewGuid()]),
            new ProposalPick(Day(5), stew.Id, null, null, new string('x', 201)),
            new ProposalPick(Day(7), rice.Id),
            new ProposalPick(Day(6), bread.Id)
        );

        await Assert.That(accepted.IsFailed).IsTrue();
        var refusals = Refusals(accepted);
        await Assert.That(refusals.Select(r => r.Index)).IsEquivalentTo([1, 2, 3, 4, 5, 6]);
        await Assert.That(refusals[0].Error).IsTypeOf<NoSuchRecipe>();
        await Assert.That(refusals[1].Error).IsTypeOf<PlannedMealScaleInvalid>();
        await Assert.That(refusals[2].Error).IsTypeOf<PlannedMealScaleInvalid>();
        await Assert.That(refusals[3].Error).IsTypeOf<PlannedMealEatersInvalid>();
        await Assert.That(refusals[4].Error).IsTypeOf<PlannedMealNoteTooLong>();
        await Assert.That(refusals[5].Error).IsTypeOf<PlannedPlaceInvalid>();
        await Assert.That(accepted.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That((await Read(system, sam)).Meals).IsEmpty();
    }

    [Test]
    public async Task A_pick_that_would_overfill_its_day_is_named_and_none_is_added()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var dal = await MakeRecipe(system, sam, "Dal");
        var chili = await MakeRecipe(system, sam, "Chili");
        for (var i = 0; i < WeekPlanRules.MaxMealsPerDay; i++)
            await PlanEatingOut(system, sam, Day(2));

        var accepted = await Accept(
            system,
            sam,
            WeekProposer.MaxPicks,
            new ProposalPick(Day(1), dal.Id),
            new ProposalPick(Day(2), chili.Id)
        );

        var refused = Refusals(accepted).Single();
        await Assert.That(refused.Index).IsEqualTo(1);
        await Assert.That(refused.Error).IsTypeOf<PlanDayFull>();
        await Assert.That(accepted.HasError<PlanDayFull>()).IsTrue();
        await Assert
            .That((await Read(system, sam)).Meals.Count(m => m.Meal.Day == Day(1)))
            .IsEqualTo(0);
    }

    [Test]
    public async Task The_most_picks_one_change_may_hold_can_be_lowered_by_the_caller()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var recipes = new List<ProposalPick>();
        for (var i = 0; i < 22; i++)
            recipes.Add(new ProposalPick(Day(i % 7), (await MakeRecipe(system, sam, $"R{i}")).Id));

        var tooMany = await Accept(system, sam, 21, [.. recipes]);
        var fits = await Accept(system, sam, 21, [.. recipes.Take(21)]);

        await Assert.That(tooMany.Errors[0]).IsTypeOf<ProposalPicksInvalid>();
        await Assert
            .That(((ProposalPicksInvalid)tooMany.Errors[0]).Problem)
            .IsEqualTo(ProposalPicksProblem.TooMany);
        await Assert.That(fits.IsSuccess).IsTrue();
        await Assert.That(fits.Value.Meals.Count).IsEqualTo(21);
    }
}
