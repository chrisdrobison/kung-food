using FluentResults;
using KungFood.Application.CookLog;
using KungFood.Application.Planning;
using KungFood.Domain.CookLog;
using KungFood.Domain.Households;
using KungFood.Domain.Planning;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.UseCases;
using TUnit.Assertions.Enums;
using static KungFood.Integration.Tests.CookLog.CookLogScenes;
using static KungFood.Integration.Tests.Planning.PlanningScenes;

namespace KungFood.Integration.Tests.Planning;

public class SuggestingMeals
{
    private static readonly DateOnly Today = GetDay(0);

    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private Task<Result<WeekProposal>> Propose(
        Caller who,
        IReadOnlyList<DateOnly>? days,
        IReadOnlyList<Guid>? without = null,
        DateOnly? week = null,
        DateOnly? today = null
    ) =>
        App.Send<Result<WeekProposal>>(
            new ProposeWeek(who, week ?? Week, days, today ?? Today, without ?? [])
        );

    private async Task<WeekProposal> ProposeSuccessfullyAsync(Caller who, params DateOnly[] days) =>
        (await Propose(who, days)).Value;

    private async Task RecordCookAsync(
        Caller who,
        Recipe recipe,
        DateOnly on,
        params CookLogVerdictInput[] verdicts
    ) => await App.RecordSuccessfullyAsync(who, recipe, CreateCookLogDraft(on, verdicts: verdicts));

    private async Task<Recipe[]> CreateRecipesAsync(Caller who, params string[] titles)
    {
        var made = new List<Recipe>();
        foreach (var title in titles)
            made.Add(await App.CreateRecipeAsync(who, title));
        return [.. made];
    }

    private static string[] GetTitles(ProposedDay day) =>
        [
            .. (day.Pick is null ? [] : new[] { day.Pick.Title }).Concat(
                day.Alternates.Select(a => a.Title)
            ),
        ];

    [Test]
    public async Task A_proposal_ranks_the_recipes_by_what_the_cook_log_says_and_names_why()
    {
        var sam = await App.CreateHouseholdAsync();
        var robin = await App.AddEaterAsync(sam, "Robin");
        var recipes = await CreateRecipesAsync(sam, "Aa refused", "Bb loved", "Cc untried verdict");
        var week = new DateOnly(2026, 12, 7);
        await RecordCookAsync(sam, recipes[0], week, CreateVerdictDraft(robin.Id, Verdict.Refused));
        await RecordCookAsync(sam, recipes[1], week, CreateVerdictDraft(robin.Id, Verdict.Loved));
        await RecordCookAsync(sam, recipes[2], week);

        var proposal = await ProposeSuccessfullyAsync(sam, GetDay(1));

        var day = proposal.Days.Single();
        await Assert
            .That(GetTitles(day))
            .IsEquivalentTo(
                ["Bb loved", "Cc untried verdict", "Aa refused"],
                CollectionOrdering.Matching
            );
        await Assert.That(day.Pick!.Title).IsEqualTo("Bb loved");
        await Assert.That(day.Pick.Reasons).Contains("Robin loved it");
        await Assert.That(day.Pick.Reasons).Contains("Cooked 7 days ago");
        await Assert.That(day.Alternates[1].Reasons).Contains("Robin refused it");
    }

    [Test]
    public async Task A_recipe_planned_this_week_is_not_proposed_and_one_planned_last_week_ranks_lower()
    {
        var sam = await App.CreateHouseholdAsync();
        var recipes = await CreateRecipesAsync(sam, "Aa last week", "Bb this week", "Cc fresh");
        await App.Plan(sam, recipes[0], GetDay(-5), week: Week.AddDays(-7));
        await App.Plan(sam, recipes[1], GetDay(5));

        var proposal = await ProposeSuccessfullyAsync(sam, GetDay(1));

        await Assert
            .That(GetTitles(proposal.Days[0]))
            .IsEquivalentTo(["Cc fresh", "Aa last week"], CollectionOrdering.Matching);
        await Assert
            .That(proposal.Days[0].Alternates.Single().Reasons)
            .IsEquivalentTo(["Never cooked", "Planned last week"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_week_varies_its_protein_by_the_catalogues_groups_and_says_so()
    {
        var sam = await App.CreateHouseholdAsync();
        await App.CreateRecipeAsync(sam, "Chicken curry", "1 lb chicken breast");
        await App.CreateRecipeAsync(sam, "Chicken salad", "1 lb chicken thigh");
        await App.CreateRecipeAsync(sam, "Baked salmon", "1 lb salmon");

        var proposal = await ProposeSuccessfullyAsync(sam, GetDay(1), GetDay(2));

        var picks = proposal.Days.Select(d => d.Pick!).ToList();
        await Assert.That(picks.Select(p => p.Title)).Contains("Baked salmon");
        await Assert
            .That(picks.Single(p => p.Title != "Baked salmon").Reasons)
            .Contains("No poultry yet this week");
    }

    [Test]
    public async Task A_week_uses_up_a_fresh_food_across_two_meals_and_names_it()
    {
        var sam = await App.CreateHouseholdAsync();
        await App.CreateRecipeAsync(sam, "Leek pie", "2 leeks");
        await App.CreateRecipeAsync(sam, "Leek soup", "1 leek");
        foreach (var i in Enumerable.Range(0, 6))
            await App.CreateRecipeAsync(sam, $"Plain rice {i}", "1 cup rice");

        var proposal = await ProposeSuccessfullyAsync(sam, GetDay(1), GetDay(4));

        await Assert
            .That(proposal.Days.Select(d => d.Pick!.Title))
            .IsEquivalentTo(["Leek pie", "Leek soup"]);
        await Assert.That(proposal.Days[0].Pick!.Reasons).Contains("Shares leek with Friday");
        await Assert.That(proposal.Days[1].Pick!.Reasons).Contains("Shares leek with Tuesday");
    }

    [Test]
    public async Task Recipes_to_leave_out_are_left_out()
    {
        var sam = await App.CreateHouseholdAsync();
        var recipes = await CreateRecipesAsync(sam, "Aa", "Bb", "Cc");

        var proposal = (await Propose(sam, [GetDay(1)], [recipes[0].Id, Guid.NewGuid()])).Value;

        await Assert.That(GetTitles(proposal.Days[0])).IsEquivalentTo(["Bb", "Cc"]);
    }

    [Test]
    public async Task Another_household_neither_has_its_recipes_proposed_nor_its_verdicts_counted()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        var mine = await CreateRecipesAsync(sam, "Aa mine", "Bb mine");
        var theirs = await CreateRecipesAsync(alex, "Zz theirs");
        await RecordCookAsync(
            alex,
            theirs[0],
            new DateOnly(2026, 12, 7),
            CreateVerdictDraft(alex.AccountId, Verdict.Loved)
        );
        await RecordCookAsync(sam, mine[0], new DateOnly(2026, 12, 7));
        await RecordCookAsync(sam, mine[1], new DateOnly(2026, 12, 7));

        var proposal = await ProposeSuccessfullyAsync(sam, GetDay(1));

        await Assert.That(GetTitles(proposal.Days[0])).IsEquivalentTo(["Aa mine", "Bb mine"]);
        await Assert.That(proposal.Days[0].Pick!.Reasons).IsEquivalentTo(["Cooked 7 days ago"]);
    }

    [Test]
    public async Task A_proposal_changes_nothing()
    {
        var sam = await App.CreateHouseholdAsync();
        await CreateRecipesAsync(sam, "Aa", "Bb");

        await ProposeSuccessfullyAsync(sam, GetDay(1));

        await Assert.That((await App.Read(sam)).Meals).IsEmpty();
    }

    [Test]
    public async Task Days_that_are_none_repeated_outside_the_week_or_before_today_are_refused_and_today_is_allowed()
    {
        var sam = await App.CreateHouseholdAsync();
        await CreateRecipesAsync(sam, "Aa");

        var none = await Propose(sam, []);
        var twice = await Propose(sam, [GetDay(1), GetDay(1)]);
        var outside = await Propose(sam, [GetDay(7)]);
        var before = await Propose(sam, [GetDay(1), GetDay(2)], today: GetDay(2));
        var onToday = await Propose(sam, [GetDay(2)], today: GetDay(2));

        await Assert.That(none.HasError<ProposalDaysInvalid>()).IsTrue();
        await Assert.That(twice.HasError<ProposalDaysInvalid>()).IsTrue();
        await Assert.That(outside.HasError<ProposalDaysInvalid>()).IsTrue();
        await Assert.That(before.HasError<ProposalDaysInvalid>()).IsTrue();
        await Assert.That(onToday.IsSuccess).IsTrue();
    }

    [Test]
    public async Task A_week_that_is_not_a_monday_is_refused_and_so_are_over_a_hundred_recipes_to_leave_out()
    {
        var sam = await App.CreateHouseholdAsync();

        var tuesday = await Propose(sam, [GetDay(2)], week: GetDay(1));
        var many = await Propose(
            sam,
            [GetDay(1)],
            [.. Enumerable.Range(0, 101).Select(_ => Guid.NewGuid())]
        );
        var enough = await Propose(
            sam,
            [GetDay(1)],
            [.. Enumerable.Range(0, 100).Select(_ => Guid.NewGuid())]
        );

        await Assert.That(tuesday.HasError<WeekInvalid>()).IsTrue();
        await Assert.That(many.HasError<ProposalWithoutTooLong>()).IsTrue();
        await Assert.That(enough.IsSuccess).IsTrue();
    }

    [Test]
    public async Task With_no_days_named_every_empty_day_from_today_on_is_proposed_for_and_none_empty_is_an_empty_proposal()
    {
        var sam = await App.CreateHouseholdAsync();
        await CreateRecipesAsync(sam, "Apple pie", "Chili", "Dal", "Eggs", "Fish");
        await App.PlanEatingOut(sam, GetDay(3));

        var open = await Propose(sam, null, today: GetDay(2));
        var past = await Propose(sam, null, today: GetDay(10));

        await Assert
            .That(open.Value.Days.Select(d => d.Day))
            .IsEquivalentTo(
                [GetDay(2), GetDay(4), GetDay(5), GetDay(6)],
                CollectionOrdering.Matching
            );
        await Assert.That(past.IsSuccess).IsTrue();
        await Assert.That(past.Value.Days).IsEmpty();
    }
}
