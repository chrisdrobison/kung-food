using FluentResults;
using KungFood.Application.CookLog;
using KungFood.Application.Planning;
using KungFood.Domain.CookLog;
using KungFood.Domain.Planning;
using KungFood.Domain.Recipes;
using KungFood.Specs.Eaters;
using KungFood.Specs.Households;
using static KungFood.Specs.Planning.PlanningScenes;
using Scenes = KungFood.Specs.CookLog.CookLogScenes;

namespace KungFood.Specs.Planning;

public class SuggestingMeals
{
    private static readonly DateOnly Today = Day(0);

    private static async Task<(SpecSystem System, SignedUpAccount Sam)> Household()
    {
        var system = await AccountsAndHouseholds.StartAsync();
        return (system, await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam"));
    }

    private static Task<Result<WeekProposal>> Propose(
        SpecSystem system,
        SignedUpAccount who,
        IReadOnlyList<DateOnly> days,
        IReadOnlyList<Guid>? without = null,
        DateOnly? week = null,
        DateOnly? today = null
    ) =>
        system.Send<Result<WeekProposal>>(
            new ProposeWeek(who.Caller, week ?? Week, days, today ?? Today, without ?? [])
        );

    private static async Task<WeekProposal> Proposed(
        SpecSystem system,
        SignedUpAccount who,
        params DateOnly[] days
    ) => (await Propose(system, who, days)).Value;

    private static string[] Titles(ProposedDay day) =>
        [
            .. (day.Pick is null ? [] : new[] { day.Pick.Title }).Concat(
                day.Alternates.Select(a => a.Title)
            ),
        ];

    private static async Task Cook(
        SpecSystem system,
        SignedUpAccount who,
        Recipe recipe,
        DateOnly on,
        params CookLogVerdictDraft[] verdicts
    ) => await Scenes.Recorded(system, who, recipe, Scenes.Draft(on, verdicts: verdicts));

    private static async Task<Recipe[]> Recipes(
        SpecSystem system,
        SignedUpAccount who,
        params string[] titles
    )
    {
        var made = new List<Recipe>();
        foreach (var title in titles)
            made.Add(await MakeRecipe(system, who, title));
        return [.. made];
    }

    [Test]
    public async Task With_nothing_known_the_days_take_recipes_by_title_ignoring_case_each_once_with_two_alternates()
    {
        var (system, sam) = await Household();
        await using var _ = system;
        await Recipes(system, sam, "pasta", "Apple pie", "Zucchini bake", "chili", "Dal");

        var proposal = await Proposed(system, sam, Day(1), Day(2));

        await Assert.That(proposal.Days.Select(d => d.Day)).IsEquivalentTo([Day(1), Day(2)]);
        await Assert.That(Titles(proposal.Days[0])).IsEquivalentTo(["Apple pie", "chili", "Dal"]);
        await Assert.That(Titles(proposal.Days[1])).IsEquivalentTo(["pasta", "Zucchini bake"]);
        await Assert.That(proposal.Days[0].Pick!.Title).IsEqualTo("Apple pie");
        await Assert.That(proposal.Days[1].Alternates.Single().Title).IsEqualTo("Zucchini bake");
    }

    [Test]
    public async Task Days_are_answered_in_date_order_whatever_order_they_were_asked_in()
    {
        var (system, sam) = await Household();
        await using var _ = system;
        await Recipes(system, sam, "Apple", "Bean");

        var proposal = await Proposed(system, sam, Day(3), Day(1));

        await Assert.That(proposal.Days.Select(d => d.Day)).IsEquivalentTo([Day(1), Day(3)]);
        await Assert.That(proposal.Days[0].Pick!.Title).IsEqualTo("Apple");
    }

    [Test]
    public async Task The_same_facts_give_the_same_answer_and_equal_titles_go_by_id()
    {
        var (system, sam) = await Household();
        await using var _ = system;
        var chilis = await Recipes(system, sam, "Chili", "Chili", "Chili");

        var first = await Proposed(system, sam, Day(1));
        var second = await Proposed(system, sam, Day(1));

        var byId = chilis.Select(c => c.Id).Order().ToArray();
        await Assert.That(first.Days[0].Pick!.RecipeId).IsEqualTo(byId[0]);
        await Assert
            .That(first.Days[0].Alternates.Select(a => a.RecipeId))
            .IsEquivalentTo(byId[1..]);
        await Assert.That(second.Days[0].Pick!.RecipeId).IsEqualTo(first.Days[0].Pick!.RecipeId);
    }

    [Test]
    public async Task A_recipe_loved_ranks_above_one_liked_above_one_tolerated_above_one_refused()
    {
        var (system, sam) = await Household();
        await using var _ = system;
        var recipes = await Recipes(
            system,
            sam,
            "Aa refused",
            "Bb tolerated",
            "Cc liked",
            "Dd loved"
        );
        var on = new DateOnly(2026, 12, 7);
        await Cook(system, sam, recipes[0], on, Scenes.Says(sam.AccountId, Verdict.Refused));
        await Cook(system, sam, recipes[1], on, Scenes.Says(sam.AccountId, Verdict.Tolerated));
        await Cook(system, sam, recipes[2], on, Scenes.Says(sam.AccountId, Verdict.Liked));
        await Cook(system, sam, recipes[3], on, Scenes.Says(sam.AccountId, Verdict.Loved));

        var proposal = await Proposed(system, sam, Day(1));

        await Assert.That(proposal.Days[0].Pick!.Title).IsEqualTo("Dd loved");
        await Assert
            .That(proposal.Days[0].Alternates.Select(a => a.Title))
            .IsEquivalentTo(["Cc liked", "Bb tolerated"]);
    }

    [Test]
    public async Task Only_the_latest_verdict_of_an_eater_counts()
    {
        var (system, sam) = await Household();
        await using var _ = system;
        var recipes = await Recipes(system, sam, "Aa turned", "Bb steady");
        await Cook(
            system,
            sam,
            recipes[0],
            new DateOnly(2026, 11, 1),
            Scenes.Says(sam.AccountId, Verdict.Loved)
        );
        await Cook(
            system,
            sam,
            recipes[0],
            new DateOnly(2026, 11, 2),
            Scenes.Says(sam.AccountId, Verdict.Refused)
        );
        await Cook(
            system,
            sam,
            recipes[1],
            new DateOnly(2026, 11, 2),
            Scenes.Says(sam.AccountId, Verdict.Tolerated)
        );

        var proposal = await Proposed(system, sam, Day(1));

        await Assert.That(proposal.Days[0].Pick!.Title).IsEqualTo("Bb steady");
        await Assert.That(proposal.Days[0].Alternates.Single().Reasons).Contains("Sam refused it");
    }

    [Test]
    public async Task Each_eaters_verdict_adds_up()
    {
        var (system, sam) = await Household();
        await using var _ = system;
        var ada = await Scenes.AddEater(system, sam, "Ada");
        var recipes = await Recipes(system, sam, "Aa split", "Bb loved by one");
        var on = new DateOnly(2026, 12, 7);
        await Cook(
            system,
            sam,
            recipes[0],
            on,
            Scenes.Says(sam.AccountId, Verdict.Loved),
            Scenes.Says(ada.Id, Verdict.Refused)
        );
        await Cook(system, sam, recipes[1], on, Scenes.Says(sam.AccountId, Verdict.Loved));

        var proposal = await Proposed(system, sam, Day(1));

        await Assert.That(proposal.Days[0].Pick!.Title).IsEqualTo("Bb loved by one");
    }

    [Test]
    public async Task Time_since_it_was_cooked_ranks_never_cooked_and_long_ago_above_recent()
    {
        var (system, sam) = await Household();
        await using var _ = system;
        var recipes = await Recipes(
            system,
            sam,
            "Aa last week",
            "Bb three weeks",
            "Cc never",
            "Dd six weeks",
            "Ee ages"
        );
        await Cook(system, sam, recipes[0], new DateOnly(2026, 12, 7));
        await Cook(system, sam, recipes[1], new DateOnly(2026, 11, 25));
        await Cook(system, sam, recipes[3], new DateOnly(2026, 11, 1));
        await Cook(system, sam, recipes[4], new DateOnly(2026, 9, 1));

        var proposal = await Proposed(system, sam, Day(0), Day(1));

        await Assert
            .That(Titles(proposal.Days[0]))
            .IsEquivalentTo(["Ee ages", "Cc never", "Dd six weeks"]);
        await Assert
            .That(Titles(proposal.Days[1]))
            .IsEquivalentTo(["Bb three weeks", "Aa last week"]);
    }

    [Test]
    public async Task The_days_since_it_was_cooked_are_counted_to_the_day_proposed()
    {
        var (system, sam) = await Household();
        await using var _ = system;
        var recipes = await Recipes(system, sam, "Aa", "Bb never");
        await Cook(system, sam, recipes[0], new DateOnly(2026, 11, 20));
        var later = Week.AddDays(21);

        var soon = await Proposed(system, sam, Day(0));
        var far = (await Propose(system, sam, [later.AddDays(2)], week: later)).Value;

        await Assert.That(soon.Days[0].Pick!.Title).IsEqualTo("Bb never");
        await Assert.That(far.Days[0].Pick!.Title).IsEqualTo("Aa");
    }

    [Test]
    public async Task A_recipe_planned_the_week_before_ranks_lower()
    {
        var (system, sam) = await Household();
        await using var _ = system;
        var recipes = await Recipes(system, sam, "Aa", "Bb");
        await PlanRecipe(system, sam, recipes[0], Day(-5), week: Week.AddDays(-7));

        var proposal = await Proposed(system, sam, Day(1));

        await Assert.That(proposal.Days[0].Pick!.Title).IsEqualTo("Bb");
        await Assert
            .That(proposal.Days[0].Alternates.Single().Reasons)
            .IsEquivalentTo(["Never cooked", "Planned last week"]);
    }

    [Test]
    public async Task A_recipe_already_planned_that_week_is_never_proposed()
    {
        var (system, sam) = await Household();
        await using var _ = system;
        var recipes = await Recipes(system, sam, "Aa", "Bb");
        await PlanRecipe(system, sam, recipes[0], Day(5));

        var proposal = await Proposed(system, sam, Day(1));

        await Assert.That(Titles(proposal.Days[0])).IsEquivalentTo(["Bb"]);
    }

    [Test]
    public async Task Recipes_to_leave_out_are_left_out()
    {
        var (system, sam) = await Household();
        await using var _ = system;
        var recipes = await Recipes(system, sam, "Aa", "Bb", "Cc");

        var proposal = (
            await Propose(system, sam, [Day(1)], without: [recipes[0].Id, Guid.NewGuid()])
        ).Value;

        await Assert.That(Titles(proposal.Days[0])).IsEquivalentTo(["Bb", "Cc"]);
    }

    [Test]
    public async Task With_fewer_recipes_than_days_the_last_days_have_none()
    {
        var (system, sam) = await Household();
        await using var _ = system;
        await Recipes(system, sam, "Aa", "Bb", "Cc");

        var proposal = await Proposed(system, sam, Day(1), Day(2), Day(3));

        await Assert.That(Titles(proposal.Days[0])).IsEquivalentTo(["Aa", "Bb", "Cc"]);
        await Assert.That(proposal.Days[1].Pick).IsNull();
        await Assert.That(proposal.Days[1].Alternates).IsEmpty();
        await Assert.That(proposal.Days[2].Pick).IsNull();
    }

    [Test]
    public async Task A_household_with_no_recipes_gets_no_pick()
    {
        var (system, sam) = await Household();
        await using var _ = system;

        var proposal = await Proposed(system, sam, Day(1));

        await Assert.That(proposal.Days.Single().Pick).IsNull();
    }

    [Test]
    public async Task Eaters_with_the_same_verdict_are_named_together_in_name_order()
    {
        var (system, sam) = await Household();
        await using var _ = system;
        var ada = await Scenes.AddEater(system, sam, "Ada");
        var robin = await Scenes.AddEater(system, sam, "Robin");
        var recipe = (await Recipes(system, sam, "Stew"))[0];
        await Cook(
            system,
            sam,
            recipe,
            new DateOnly(2026, 12, 7),
            Scenes.Says(sam.AccountId, Verdict.Loved),
            Scenes.Says(ada.Id, Verdict.Loved),
            Scenes.Says(robin.Id, Verdict.Refused)
        );

        var proposal = await Proposed(system, sam, Day(0));

        await Assert
            .That(proposal.Days[0].Pick!.Reasons)
            .IsEquivalentTo(["Ada and Sam loved it", "Robin refused it", "Cooked 7 days ago"]);
    }

    [Test]
    public async Task More_than_three_names_become_a_count_and_at_most_three_reasons_are_given()
    {
        var (system, sam) = await Household();
        await using var _ = system;
        var ada = await Scenes.AddEater(system, sam, "Ada");
        var robin = await Scenes.AddEater(system, sam, "Robin");
        var kit = await Scenes.AddEater(system, sam, "Kit");
        var recipe = (await Recipes(system, sam, "Stew"))[0];
        await Cook(
            system,
            sam,
            recipe,
            new DateOnly(2026, 12, 7),
            Scenes.Says(sam.AccountId, Verdict.Loved),
            Scenes.Says(ada.Id, Verdict.Loved),
            Scenes.Says(robin.Id, Verdict.Loved),
            Scenes.Says(kit.Id, Verdict.Loved)
        );
        var others = await Recipes(system, sam, "Soup");
        await Cook(
            system,
            sam,
            others[0],
            new DateOnly(2026, 12, 7),
            Scenes.Says(ada.Id, Verdict.Loved),
            Scenes.Says(kit.Id, Verdict.Liked),
            Scenes.Says(robin.Id, Verdict.Refused)
        );
        await PlanRecipe(system, sam, others[0], Day(-5), week: Week.AddDays(-7));

        var proposal = await Proposed(system, sam, Day(0));

        await Assert
            .That(proposal.Days[0].Pick!.Reasons)
            .IsEquivalentTo(["4 people loved it", "Cooked 7 days ago"]);
        await Assert
            .That(proposal.Days[0].Alternates.Single().Reasons)
            .IsEquivalentTo(["Ada loved it", "Kit liked it", "Robin refused it"]);
    }

    [Test]
    public async Task Recency_is_said_as_never_cooked_or_weeks_or_days()
    {
        var (system, sam) = await Household();
        await using var _ = system;
        var recipes = await Recipes(system, sam, "Aa never", "Bb weeks", "Cc days");
        await Cook(system, sam, recipes[1], new DateOnly(2026, 11, 2));
        await Cook(system, sam, recipes[2], new DateOnly(2026, 12, 8));

        var proposal = await Proposed(system, sam, Day(0));

        var reasons = proposal
            .Days[0]
            .Alternates.Prepend(proposal.Days[0].Pick!)
            .ToDictionary(r => r.Title, r => r.Reasons);
        await Assert.That(reasons["Aa never"]).IsEquivalentTo(["Never cooked"]);
        await Assert.That(reasons["Bb weeks"]).IsEquivalentTo(["Not cooked for 6 weeks"]);
        await Assert.That(reasons["Cc days"]).IsEquivalentTo(["Cooked 6 days ago"]);
    }

    [Test]
    public async Task A_proposal_changes_nothing()
    {
        var (system, sam) = await Household();
        await using var _ = system;
        await Recipes(system, sam, "Aa", "Bb");

        await Proposed(system, sam, Day(1));

        await Assert.That((await Read(system, sam)).Meals).IsEmpty();
    }

    [Test]
    public async Task Days_that_are_none_repeated_outside_the_week_or_before_today_are_refused()
    {
        var (system, sam) = await Household();
        await using var _ = system;
        await Recipes(system, sam, "Aa");

        var none = await Propose(system, sam, []);
        var twice = await Propose(system, sam, [Day(1), Day(1)]);
        var outside = await Propose(system, sam, [Day(7)]);
        var before = await Propose(system, sam, [Day(1), Day(2)], today: Day(2));

        await Assert.That(none.HasError<ProposalDaysInvalid>()).IsTrue();
        await Assert.That(twice.HasError<ProposalDaysInvalid>()).IsTrue();
        await Assert.That(outside.HasError<ProposalDaysInvalid>()).IsTrue();
        await Assert.That(before.HasError<ProposalDaysInvalid>()).IsTrue();
    }

    [Test]
    public async Task Today_itself_is_allowed()
    {
        var (system, sam) = await Household();
        await using var _ = system;
        await Recipes(system, sam, "Aa");

        var today = await Propose(system, sam, [Day(2)], today: Day(2));

        await Assert.That(today.IsSuccess).IsTrue();
    }

    [Test]
    public async Task A_week_that_does_not_start_on_a_monday_is_refused_and_so_are_over_a_hundred_recipes_to_leave_out()
    {
        var (system, sam) = await Household();
        await using var _ = system;

        var tuesday = await Propose(system, sam, [Day(2)], week: Day(1));
        var many = await Propose(
            system,
            sam,
            [Day(1)],
            without: [.. Enumerable.Range(0, 101).Select(_ => Guid.NewGuid())]
        );
        var enough = await Propose(
            system,
            sam,
            [Day(1)],
            without: [.. Enumerable.Range(0, 100).Select(_ => Guid.NewGuid())]
        );

        await Assert.That(tuesday.HasError<WeekInvalid>()).IsTrue();
        await Assert.That(many.HasError<ProposalWithoutTooLong>()).IsTrue();
        await Assert.That(enough.IsSuccess).IsTrue();
    }

    [Test]
    public async Task Another_household_neither_has_its_recipes_proposed_nor_its_verdicts_counted()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");
        var mine = await Recipes(system, sam, "Aa mine", "Bb mine");
        var theirs = await Recipes(system, alex, "Zz theirs");
        await Cook(
            system,
            alex,
            theirs[0],
            new DateOnly(2026, 12, 7),
            Scenes.Says(alex.AccountId, Verdict.Loved)
        );
        await Cook(system, sam, mine[0], new DateOnly(2026, 12, 7));
        await Cook(system, sam, mine[1], new DateOnly(2026, 12, 7));

        var proposal = await Proposed(system, sam, Day(1));

        await Assert.That(Titles(proposal.Days[0])).IsEquivalentTo(["Aa mine", "Bb mine"]);
        await Assert.That(proposal.Days[0].Pick!.Reasons).IsEquivalentTo(["Cooked 7 days ago"]);
    }

    [Test]
    public async Task With_no_days_named_every_empty_day_from_today_on_is_proposed_for()
    {
        var (system, sam) = await Household();
        await using var _ = system;
        await Recipes(system, sam, "Apple pie", "Chili", "Dal", "Eggs", "Fish");
        await PlanEatingOut(system, sam, Day(3));

        var proposal = (
            await system.Send<Result<WeekProposal>>(
                new ProposeWeek(sam.Caller, Week, null, Day(2), [])
            )
        ).Value;

        await Assert
            .That(proposal.Days.Select(d => d.Day))
            .IsEquivalentTo([Day(2), Day(4), Day(5), Day(6)]);
    }

    [Test]
    public async Task With_no_days_named_and_none_empty_from_today_on_the_proposal_is_empty_not_an_error()
    {
        var (system, sam) = await Household();
        await using var _ = system;
        await Recipes(system, sam, "Dal");

        var proposal = await system.Send<Result<WeekProposal>>(
            new ProposeWeek(sam.Caller, Week, null, Day(10), [])
        );

        await Assert.That(proposal.IsSuccess).IsTrue();
        await Assert.That(proposal.Value.Days).IsEmpty();
    }
}
