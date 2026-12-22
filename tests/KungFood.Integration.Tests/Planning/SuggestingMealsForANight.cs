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
    ) => App.Send<Result<WeekProposal>>(new ProposeWeek(who, Week, days, GetDay(0), [], nights));

    private static string[] GetTitles(ProposedDay day) =>
        [
            .. (day.Pick is null ? [] : new[] { day.Pick.Title }).Concat(
                day.Alternates.Select(a => a.Title)
            ),
        ];

    [Test]
    public async Task A_night_has_its_own_eaters_and_budget_and_each_is_answered_with_the_night_it_was_made_for()
    {
        var sam = await App.CreateHouseholdAsync();
        var robin = await App.AddEaterAsync(sam, "Robin");
        await App.CreateTimedRecipeAsync(sam, "Aa slow roast", 180);
        await App.CreateTimedRecipeAsync(sam, "Bb quick eggs", 15);
        await App.CreateTimedRecipeAsync(sam, "Cc untimed", null);
        await App.Send<Result<Eater>>(
            new SetEaterFoods(sam, robin.Id, [new("peanut", FoodExclusionKind.Allergy)])
        );
        await App.CreateTimedRecipeAsync(sam, "Dd satay", 20, "1/2 cup peanuts");

        var proposal = (
            await Propose(
                sam,
                [GetDay(1), GetDay(2)],
                new ProposalNightInput(GetDay(1), [sam.AccountId], 30),
                new ProposalNightInput(GetDay(2), [robin.Id])
            )
        ).Value;

        var quick = proposal.Days[0];
        await Assert.That(GetTitles(quick)).DoesNotContain("Aa slow roast");
        await Assert.That(quick.BudgetMinutes).IsEqualTo(30);
        await Assert.That(quick.Eaters.Select(e => e.Id)).IsEquivalentTo([sam.AccountId]);
        await Assert.That(quick.Pick!.Reasons.Any(r => r.StartsWith("Ready in "))).IsTrue();
        var open = proposal.Days[1];
        await Assert.That(GetTitles(open)).DoesNotContain("Dd satay");
        await Assert.That(open.Pick).IsNotNull();
        await Assert.That(open.BudgetMinutes).IsNull();
        await Assert.That(open.Eaters.Select(e => e.Id)).IsEquivalentTo([robin.Id]);
    }

    [Test]
    public async Task A_night_with_nothing_given_is_for_every_eater_with_no_limit()
    {
        var sam = await App.CreateHouseholdAsync();
        var robin = await App.AddEaterAsync(sam, "Robin");
        await App.CreateRecipeAsync(sam, "Soup");

        var proposal = (await Propose(sam, [GetDay(1)])).Value;

        await Assert
            .That(proposal.Days.Single().Eaters.Select(e => e.Id))
            .Contains(sam.AccountId)
            .And.Contains(robin.Id);
        await Assert.That(proposal.Days.Single().BudgetMinutes).IsNull();
    }

    [Test]
    public async Task A_food_one_eater_does_not_eat_takes_a_recipe_off_only_the_nights_they_eat()
    {
        var sam = await App.CreateHouseholdAsync();
        var robin = await App.AddEaterAsync(sam, "Robin");
        await App.CreateRecipeAsync(sam, "Satay", "1/2 cup peanuts");
        await App.Send<Result<Eater>>(
            new SetEaterFoods(sam, robin.Id, [new("peanut", FoodExclusionKind.Allergy)])
        );

        var proposal = (
            await Propose(
                sam,
                [GetDay(1), GetDay(2)],
                new ProposalNightInput(GetDay(1), [sam.AccountId, robin.Id]),
                new ProposalNightInput(GetDay(2), [sam.AccountId])
            )
        ).Value;

        await Assert.That(proposal.Days[0].Pick).IsNull();
        await Assert.That(proposal.Days[1].Pick!.Title).IsEqualTo("Satay");
        await Assert.That(proposal.LeftOut).IsEqualTo(0);
    }

    [Test]
    public async Task A_recipe_an_eater_of_the_night_refused_at_their_last_two_verdicts_is_not_proposed_for_it()
    {
        var sam = await App.CreateHouseholdAsync();
        var robin = await App.AddEaterAsync(sam, "Robin");
        var twice = await App.CreateRecipeAsync(sam, "Aa refused twice");
        var once = await App.CreateRecipeAsync(sam, "Bb refused once");
        await App.RecordSuccessfullyAsync(
            sam,
            twice,
            CreateCookLogDraft(
                new DateOnly(2026, 11, 1),
                verdicts: CreateVerdictDraft(robin.Id, Verdict.Refused)
            )
        );
        await App.RecordSuccessfullyAsync(
            sam,
            twice,
            CreateCookLogDraft(
                new DateOnly(2026, 12, 5),
                verdicts: CreateVerdictDraft(robin.Id, Verdict.Refused)
            )
        );
        await App.RecordSuccessfullyAsync(
            sam,
            once,
            CreateCookLogDraft(
                new DateOnly(2026, 11, 1),
                verdicts: CreateVerdictDraft(robin.Id, Verdict.Liked)
            )
        );
        await App.RecordSuccessfullyAsync(
            sam,
            once,
            CreateCookLogDraft(
                new DateOnly(2026, 12, 5),
                verdicts: CreateVerdictDraft(robin.Id, Verdict.Refused)
            )
        );

        var proposal = (
            await Propose(
                sam,
                [GetDay(1), GetDay(2)],
                new ProposalNightInput(GetDay(1), [robin.Id]),
                new ProposalNightInput(GetDay(2), [sam.AccountId])
            )
        ).Value;

        await Assert.That(GetTitles(proposal.Days[0])).IsEquivalentTo(["Bb refused once"]);
        await Assert.That(GetTitles(proposal.Days[1])).IsEquivalentTo(["Aa refused twice"]);
    }

    [Test]
    public async Task A_budget_out_of_range_eaters_that_are_not_valid_and_a_night_not_asked_for_are_refused()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        await App.CreateRecipeAsync(sam, "Soup");

        var tooShort = await Propose(sam, [GetDay(1)], new ProposalNightInput(GetDay(1), null, 4));
        var tooLong = await Propose(sam, [GetDay(1)], new ProposalNightInput(GetDay(1), null, 601));
        var none = await Propose(sam, [GetDay(1)], new ProposalNightInput(GetDay(1), []));
        var stranger = await Propose(
            sam,
            [GetDay(1)],
            new ProposalNightInput(GetDay(1), [alex.AccountId])
        );
        var elsewhere = await Propose(sam, [GetDay(1)], new ProposalNightInput(GetDay(2)));
        var twice = await Propose(
            sam,
            [GetDay(1)],
            new ProposalNightInput(GetDay(1)),
            new ProposalNightInput(GetDay(1))
        );

        await Assert.That(tooShort.HasError<ProposalBudgetInvalid>()).IsTrue();
        await Assert.That(tooLong.HasError<ProposalBudgetInvalid>()).IsTrue();
        await Assert.That(none.HasError<PlannedMealEatersInvalid>()).IsTrue();
        await Assert.That(stranger.HasError<PlannedMealEatersInvalid>()).IsTrue();
        await Assert.That(elsewhere.HasError<ProposalDaysInvalid>()).IsTrue();
        await Assert.That(twice.HasError<ProposalDaysInvalid>()).IsTrue();
    }
}
