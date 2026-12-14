using FluentResults;
using KungFood.Application.Eaters;
using KungFood.Application.Planning;
using KungFood.Domain.CookLog;
using KungFood.Domain.Eaters;
using KungFood.Domain.Households;
using KungFood.Domain.Planning;
using KungFood.Integration.Tests.UseCases;
using TUnit.Assertions.Enums;
using static KungFood.Integration.Tests.CookLog.CookLogScenes;
using static KungFood.Integration.Tests.Planning.PlanningScenes;

namespace KungFood.Integration.Tests.Planning;

public class SuggestingMealsForANight
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private Task<Result<WeekProposal>> Propose(
        Caller who,
        DateOnly[] days,
        params ProposalNightInput[] nights
    ) => App.Send<Result<WeekProposal>>(new ProposeWeek(who, Week, days, Day(0), [], nights));

    private static string[] Titles(ProposedDay day) =>
        [
            .. (day.Pick is null ? [] : new[] { day.Pick.Title }).Concat(
                day.Alternates.Select(a => a.Title)
            ),
        ];

    [Test]
    public async Task A_night_has_its_own_eaters_and_budget_and_each_is_answered_with_the_night_it_was_made_for()
    {
        var sam = await App.NewHouseholdAsync();
        var robin = await App.Eater(sam, "Robin");
        await App.RecipeTaking(sam, "Aa slow roast", 180);
        await App.RecipeTaking(sam, "Bb quick eggs", 15);
        await App.RecipeTaking(sam, "Cc untimed", null);
        await App.Send<Result<Eater>>(
            new SetEaterFoods(sam, robin.Id, [new("peanut", FoodExclusionKind.Allergy)])
        );
        await App.RecipeTaking(sam, "Dd satay", 20, "1/2 cup peanuts");

        var proposal = (
            await Propose(
                sam,
                [Day(1), Day(2)],
                new ProposalNightInput(Day(1), [sam.AccountId], 30),
                new ProposalNightInput(Day(2), [robin.Id])
            )
        ).Value;

        var quick = proposal.Days[0];
        await Assert
            .That(Titles(quick))
            .IsEquivalentTo(
                ["Bb quick eggs", "Dd satay", "Cc untimed"],
                CollectionOrdering.Matching
            );
        await Assert.That(quick.BudgetMinutes).IsEqualTo(30);
        await Assert.That(quick.Eaters.Select(e => e.Id)).IsEquivalentTo([sam.AccountId]);
        await Assert.That(quick.Pick!.Reasons).Contains("Ready in 15 minutes");
        var open = proposal.Days[1];
        await Assert.That(Titles(open)).IsEquivalentTo(["Aa slow roast"]);
        await Assert.That(open.BudgetMinutes).IsNull();
        await Assert.That(open.Eaters.Select(e => e.Id)).IsEquivalentTo([robin.Id]);
    }

    [Test]
    public async Task A_night_with_nothing_given_is_for_every_eater_with_no_limit()
    {
        var sam = await App.NewHouseholdAsync();
        var robin = await App.Eater(sam, "Robin");
        await App.Recipe(sam, "Soup");

        var proposal = (await Propose(sam, [Day(1)])).Value;

        await Assert
            .That(proposal.Days.Single().Eaters.Select(e => e.Id))
            .Contains(sam.AccountId)
            .And.Contains(robin.Id);
        await Assert.That(proposal.Days.Single().BudgetMinutes).IsNull();
    }

    [Test]
    public async Task A_food_one_eater_does_not_eat_takes_a_recipe_off_only_the_nights_they_eat()
    {
        var sam = await App.NewHouseholdAsync();
        var robin = await App.Eater(sam, "Robin");
        await App.Recipe(sam, "Satay", "1/2 cup peanuts");
        await App.Send<Result<Eater>>(
            new SetEaterFoods(sam, robin.Id, [new("peanut", FoodExclusionKind.Allergy)])
        );

        var proposal = (
            await Propose(
                sam,
                [Day(1), Day(2)],
                new ProposalNightInput(Day(1), [sam.AccountId, robin.Id]),
                new ProposalNightInput(Day(2), [sam.AccountId])
            )
        ).Value;

        await Assert.That(proposal.Days[0].Pick).IsNull();
        await Assert.That(proposal.Days[1].Pick!.Title).IsEqualTo("Satay");
        await Assert.That(proposal.LeftOut).IsEqualTo(0);
    }

    [Test]
    public async Task A_recipe_an_eater_of_the_night_refused_at_their_last_two_verdicts_is_not_proposed_for_it()
    {
        var sam = await App.NewHouseholdAsync();
        var robin = await App.Eater(sam, "Robin");
        var twice = await App.Recipe(sam, "Aa refused twice");
        var once = await App.Recipe(sam, "Bb refused once");
        await App.Recorded(
            sam,
            twice,
            Draft(new DateOnly(2026, 11, 1), verdicts: Says(robin.Id, Verdict.Refused))
        );
        await App.Recorded(
            sam,
            twice,
            Draft(new DateOnly(2026, 12, 5), verdicts: Says(robin.Id, Verdict.Refused))
        );
        await App.Recorded(
            sam,
            once,
            Draft(new DateOnly(2026, 11, 1), verdicts: Says(robin.Id, Verdict.Liked))
        );
        await App.Recorded(
            sam,
            once,
            Draft(new DateOnly(2026, 12, 5), verdicts: Says(robin.Id, Verdict.Refused))
        );

        var proposal = (
            await Propose(
                sam,
                [Day(1), Day(2)],
                new ProposalNightInput(Day(1), [robin.Id]),
                new ProposalNightInput(Day(2), [sam.AccountId])
            )
        ).Value;

        await Assert.That(Titles(proposal.Days[0])).IsEquivalentTo(["Bb refused once"]);
        await Assert.That(Titles(proposal.Days[1])).IsEquivalentTo(["Aa refused twice"]);
    }

    [Test]
    public async Task A_budget_out_of_range_eaters_that_are_not_valid_and_a_night_not_asked_for_are_refused()
    {
        var (sam, alex) = await App.TwoHouseholdsAsync();
        await App.Recipe(sam, "Soup");

        var tooShort = await Propose(sam, [Day(1)], new ProposalNightInput(Day(1), null, 4));
        var tooLong = await Propose(sam, [Day(1)], new ProposalNightInput(Day(1), null, 601));
        var none = await Propose(sam, [Day(1)], new ProposalNightInput(Day(1), []));
        var stranger = await Propose(
            sam,
            [Day(1)],
            new ProposalNightInput(Day(1), [alex.AccountId])
        );
        var elsewhere = await Propose(sam, [Day(1)], new ProposalNightInput(Day(2)));
        var twice = await Propose(
            sam,
            [Day(1)],
            new ProposalNightInput(Day(1)),
            new ProposalNightInput(Day(1))
        );

        await Assert.That(tooShort.HasError<ProposalBudgetInvalid>()).IsTrue();
        await Assert.That(tooLong.HasError<ProposalBudgetInvalid>()).IsTrue();
        await Assert.That(none.HasError<PlannedMealEatersInvalid>()).IsTrue();
        await Assert.That(stranger.HasError<PlannedMealEatersInvalid>()).IsTrue();
        await Assert.That(elsewhere.HasError<ProposalDaysInvalid>()).IsTrue();
        await Assert.That(twice.HasError<ProposalDaysInvalid>()).IsTrue();
    }
}
