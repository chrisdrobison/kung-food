using System.ComponentModel;
using FluentResults;
using KungFood.Application.Planning;
using KungFood.Application.Recipes;
using KungFood.Contracts;
using KungFood.Domain.Planning;
using KungFood.Web.Auth;
using KungFood.Web.Mapping;
using KungFood.Web.Mcp.Inputs;
using KungFood.Web.Mcp.Outputs;
using Microsoft.AspNetCore.Authorization;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Wolverine;

namespace KungFood.Web.Mcp;

[McpServerToolType]
internal sealed class PlanTools(IMessageBus bus, IHttpContextAccessor http, TimeProvider clock)
{
    private const int MaxMeals = 21;
    private const string OutsideWeeks =
        "That date is outside the weeks the plan can hold (1900 to 2999).";

    [McpServerTool(
        Name = "get_week_plan",
        Title = "Read a week's meal plan",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false,
        OutputSchemaType = typeof(Outputs.WeekPlanOutput),
        UseStructuredContent = true
    )]
    [Description(
        "Reads the household's meal plan for one week, Monday to Sunday: for each day the meals with their titles, who eats, the scale, any note, "
            + "how it went (cooked with each eater's verdict, or not cooked) and any food a meal's eaters do not eat. Weeks start on Monday. Read-only."
    )]
    public async Task<CallToolResult> GetWeekPlan(
        [Description(
            "Any date in the week, as yyyy-MM-dd. Omit for the current week (by the server's UTC date)."
        )]
            string? date = null,
        CancellationToken cancellationToken = default
    )
    {
        DateOnly day;
        if (date is null)
            day = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        else if (!DateOnly.TryParseExact(date.Trim(), "yyyy-MM-dd", out day))
            return McpReply.Error(
                "date must be a calendar date written yyyy-MM-dd, such as 2026-12-14."
            );

        var read = await bus.InvokeAsync<Result<WeekPlanView>>(
            new GetWeekPlan(http.HttpContext!.GetCaller(), WeekPlanRules.GetMonday(day)),
            cancellationToken
        );
        return read.IsFailed ? McpReply.Error(OutsideWeeks) : WeekPlanReply.From(read.Value);
    }

    [McpServerTool(
        Name = "get_planning_context",
        Title = "Read what a week's plan should weigh",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false,
        OutputSchemaType = typeof(Outputs.PlanningContextOutput),
        UseStructuredContent = true
    )]
    [Description(
        "Reads, for one week, what the app's planner weighs: the days from today on that have no meal; each eater with their id, diets and the foods they are allergic to or avoid; "
            + "the recipes cooked most recently (up to 40), each with when it was last cooked, each eater's newest verdict and who refused it twice (it is never proposed on a night they eat); "
            + "the foods on hand in the pantry with their use-by dates (up to 100); and the household's recipe tags (up to 50). "
            + "Call it before propose_week_plan or validate_week_plan: eater ids go in nights and eaterIds, tags and food ids in preferences. Read-only."
    )]
    public async Task<CallToolResult> GetPlanningContext(
        [Description(
            "Any date in the week, as yyyy-MM-dd. Omit for the current week (by the server's UTC date)."
        )]
            string? date = null,
        CancellationToken cancellationToken = default
    )
    {
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        DateOnly day;
        if (date is null)
            day = today;
        else if (!DateOnly.TryParseExact(date.Trim(), "yyyy-MM-dd", out day))
            return McpReply.Error(
                "date must be a calendar date written yyyy-MM-dd, such as 2026-12-14."
            );

        var read = await bus.InvokeAsync<Result<PlanningContext>>(
            new GetPlanningContext(
                http.HttpContext!.GetCaller(),
                WeekPlanRules.GetMonday(day),
                today
            ),
            cancellationToken
        );
        return read.IsFailed ? McpReply.Error(OutsideWeeks) : PlanningContextReply.From(read.Value);
    }

    [McpServerTool(
        Name = "propose_week_plan",
        Title = "Propose meals for a week",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false,
        OutputSchemaType = typeof(Outputs.WeekProposalOutput),
        UseStructuredContent = true
    )]
    [Description(
        "Proposes a recipe, with up to two alternates and short reasons, for each empty day of a week from today on, as the app's Suggest meals does. "
            + "The picks come from the app's own planner: each eater's latest verdict on a recipe, how long since it was cooked and what last week held; "
            + "a recipe is never proposed for a night when someone eating that night is allergic to or avoids a food in it, when it takes longer than that night's time limit, or when someone eating that night refused it at their last two verdicts; "
            + "recipes kept from every night by a food are counted. Give nights to say who eats and how many minutes the cook has on some days (default: everyone, no limit). "
            + "Each proposed day answers with its eaters (ids): pass them as eaterIds to commit_week_plan so a meal is added for the people it was chosen for. "
            + "To keep picks and ask again for the rest, give them as locked (day and recipeId of an earlier answer): they stay, count for the week, and only the other days are chosen; a kept pick that breaks a rule of its night is refused. "
            + "Give leftoversNights to make that many of the days leftovers of an earlier pick (one to three days before it): the answer marks each such day with leftovers and the pick it is of with scale 2; commit the leftovers as an entry with leftovers true and that recipe, and the pick at scale 2. "
            + "Give preferences (at most 12) for wishes about the week, such as at least one soup night, seafood on Friday, use spinach or no mushroom: they are kept by points, never against a night's rules, and the answer says for each whether the week meets it. "
            + "Give pantryFirst (off, some or most) to prefer recipes whose main foods the household's pantry already has, and that use food before its use-by date: a preference, not a rule, so it never removes a recipe or outweighs a wish. "
            + "Nothing is saved. You may put your own choices into commit_week_plan instead of the picks. Read-only."
    )]
    public async Task<CallToolResult> ProposeWeekPlan(
        [Description(
            "Any date in the week, as yyyy-MM-dd. Omit for the current week (by the server's UTC date)."
        )]
            string? date = null,
        [Description(
            "The days of that week to fill, as yyyy-MM-dd, none before today. Omit for every day of the week from today on that has no meal."
        )]
            IReadOnlyList<string>? days = null,
        [Description(
            "Who eats and the time limit for some of those days. A day with no entry is for everyone with no limit."
        )]
            IReadOnlyList<NightEntry>? nights = null,
        [Description(
            "Picks of an earlier answer to keep on their days; the other days are chosen again."
        )]
            IReadOnlyList<LockedPickEntry>? locked = null,
        [Description(
            "How many of the days to give to leftovers of an earlier pick: none by default, at most one fewer than the days."
        )]
            int leftoversNights = 0,
        [Description(
            "Wishes for the week, at most 12: nights, day, use-food or avoid-food. A tag must be one of the household's recipe tags and a food a catalogue food id."
        )]
            IReadOnlyList<PreferenceEntry>? preferences = null,
        [Description(
            "How much to prefer recipes whose main foods the pantry has: off (the default), some or most. A preference, not a rule."
        )]
            string? pantryFirst = null,
        CancellationToken cancellationToken = default
    )
    {
        var pantry = pantryFirst?.Trim().ToLowerInvariant() switch
        {
            null or "" or "off" => (PantryFirst?)PantryFirst.Off,
            "some" => PantryFirst.Some,
            "most" => PantryFirst.Most,
            _ => null,
        };
        if (pantry is null)
            return McpReply.Error(
                $"\"{pantryFirst}\" is not a pantryFirst setting: off, some or most."
            );
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var anchor = today;
        if (date is not null && !DateOnly.TryParseExact(date.Trim(), "yyyy-MM-dd", out anchor))
            return McpReply.Error(
                "date must be a calendar date written yyyy-MM-dd, such as 2026-12-14."
            );
        List<DateOnly>? named = null;
        if (days is not null)
        {
            named = [];
            foreach (var text in days)
            {
                if (!DateOnly.TryParseExact(text?.Trim(), "yyyy-MM-dd", out var one))
                    return McpReply.Error(
                        $"\"{text}\" is not a calendar date written yyyy-MM-dd; days are dates of the week."
                    );
                named.Add(one);
            }
        }

        List<ProposalNightInput>? asked = null;
        if (nights is not null)
        {
            asked = [];
            foreach (var night in nights)
            {
                if (!DateOnly.TryParseExact(night.Day?.Trim(), "yyyy-MM-dd", out var nightDay))
                    return McpReply.Error(
                        $"\"{night.Day}\" is not a calendar date written yyyy-MM-dd; a night's day is one of the days being proposed for."
                    );
                if (night.EaterIds?.Any(e => !Guid.TryParse(e, out _)) == true)
                    return McpReply.Error(
                        "an eater id is not an id; use the ids get_week_plan gives."
                    );
                asked.Add(
                    new ProposalNightInput(
                        nightDay,
                        night.EaterIds?.Select(Guid.Parse).ToList(),
                        night.BudgetMinutes
                    )
                );
            }
        }

        List<LockedPick>? kept = null;
        if (locked is not null)
        {
            kept = [];
            foreach (var entry in locked)
            {
                if (!DateOnly.TryParseExact(entry.Day?.Trim(), "yyyy-MM-dd", out var keptDay))
                    return McpReply.Error(
                        $"\"{entry.Day}\" is not a calendar date written yyyy-MM-dd; a kept pick's day is one of the days being proposed for."
                    );
                if (!Guid.TryParse(entry.RecipeId, out var keptRecipe))
                    return McpReply.Error(
                        "a locked recipeId is not a recipe id; use the id propose_week_plan gave as the pick."
                    );
                kept.Add(new LockedPick(keptDay, keptRecipe));
            }
        }

        List<WeekPreference>? wished = null;
        if (preferences is not null)
        {
            wished = [];
            foreach (var entry in preferences)
            {
                var read = ReadPreference(entry);
                if (read.Error is not null)
                    return McpReply.Error(read.Error);
                wished.Add(read.Preference!);
            }
        }

        var monday = WeekPlanRules.GetMonday(anchor);
        var proposed = await bus.InvokeAsync<Result<WeekProposal>>(
            new ProposeWeek(
                http.HttpContext!.GetCaller(),
                monday,
                named,
                today,
                [],
                asked,
                kept,
                leftoversNights,
                wished,
                pantry.Value
            ),
            cancellationToken
        );
        return proposed.HasError<WeekInvalid>() ? McpReply.Error(OutsideWeeks)
            : proposed.HasError<ProposalDaysInvalid>()
                ? McpReply.Error(
                    "days must be 1 or more different days of that week (Monday to Sunday), none before today, and each night's day one of them, named once."
                )
            : proposed.HasError<ProposalBudgetInvalid>()
                ? McpReply.Error("budgetMinutes must be from 5 to 600 minutes, or left out.")
            : proposed.HasError<PlannedMealEatersInvalid>()
                ? McpReply.Error(
                    "a night's eaterIds must be one or more different eaters of the household, from get_week_plan's eaterRefs; leave them out for everyone."
                )
            : proposed.IsFailed && proposed.Errors[0] is ProposalLeftoversInvalid leftoversRefusal
                ? McpReply.Error(
                    leftoversRefusal.Max == 0
                        ? "leftoversNights must be 0: these days leave no night to give to leftovers."
                        : $"leftoversNights must be from 0 to {leftoversRefusal.Max}, leaving a night to cook on."
                )
            : proposed.IsFailed && proposed.Errors[0] is LockedPicksRefused lockRefusal
                ? McpReply.Error(
                    "Nothing was proposed: "
                        + string.Join(
                            "; ",
                            lockRefusal.Meals.Select(m =>
                                $"the kept pick {m.Title} on {m.Meal.Day:yyyy-MM-dd} breaks a rule of that night ("
                                + string.Join(
                                    ", ",
                                    m.Faults.Select(f => PlanCheckReply.Describe(f.Fault))
                                )
                                + ")"
                            )
                        )
                        + ". Leave it out of locked, or change who eats that night."
                )
            : proposed.IsFailed && proposed.Errors[0] is ProposalPreferenceInvalid preferenceRefusal
                ? McpReply.Error(
                    preferenceRefusal.Problem switch
                    {
                        PreferenceProblem.TooMany =>
                            $"preferences takes at most {WeekPreferenceRules.Max}.",
                        PreferenceProblem.Counts =>
                            $"a nights preference needs min from 0 to {WeekPreferenceRules.MaxNights} and max at least min.",
                        PreferenceProblem.DayNotProposed =>
                            "a day preference must name one of the days being proposed for.",
                        PreferenceProblem.DayKept =>
                            "a day with a locked pick cannot have a preference.",
                        PreferenceProblem.UnknownTag =>
                            "a preference's tag is not a recipe tag of this household.",
                        PreferenceProblem.UnknownFood =>
                            "a preference's foodId is not a catalogue food id.",
                        _ =>
                            "a preference gives the fields its kind uses and no others: nights and day take a meal (one of tag, group or meatless true), nights also min and max, day also day, use-food and avoid-food take only foodId.",
                    }
                )
            : proposed.IsFailed && proposed.Errors[0] is ProposalPicksInvalid
                ? McpReply.Error(
                    "each locked recipe must be named once and must not already be in the week's plan."
                )
            : proposed.IsFailed ? McpReply.Error(proposed.Errors[0].Message)
            : WeekProposalReply.From(monday, proposed.Value);
    }

    private static (WeekPreference? Preference, string? Error) ReadPreference(PreferenceEntry entry)
    {
        var kind = entry.Kind?.Trim().ToLowerInvariant() switch
        {
            "nights" => ProposalPreferenceKind.Nights,
            "day" => ProposalPreferenceKind.Day,
            "use-food" => ProposalPreferenceKind.UseFood,
            "avoid-food" => ProposalPreferenceKind.AvoidFood,
            _ => (ProposalPreferenceKind?)null,
        };
        if (kind is null)
            return (
                null,
                $"\"{entry.Kind}\" is not a preference kind: nights, day, use-food or avoid-food."
            );
        ProteinGroup? group = null;
        if (entry.Meal?.Group is { } text)
        {
            if (!Enum.TryParse<ProteinGroup>(text.Trim(), true, out var parsed))
                return (
                    null,
                    $"\"{text}\" is not a protein group: Meat, Poultry, Seafood, Legume or Egg."
                );
            group = parsed;
        }
        DateOnly? day = null;
        if (entry.Day is not null)
        {
            if (!DateOnly.TryParseExact(entry.Day.Trim(), "yyyy-MM-dd", out var parsedDay))
                return (null, $"\"{entry.Day}\" is not a calendar date written yyyy-MM-dd.");
            day = parsedDay;
        }
        return (
            new ProposalPreferenceRequest(
                kind.Value,
                entry.Meal is null
                    ? null
                    : new ProposalMealKind(entry.Meal.Tag, group, entry.Meal.Meatless),
                entry.Min,
                entry.Max,
                day,
                entry.FoodId
            ).ToPreference(),
            null
        );
    }

    [McpServerTool(
        Name = "validate_week_plan",
        Title = "Check a meal plan against the hard rules",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false,
        OutputSchemaType = typeof(Outputs.PlanCheckOutput),
        UseStructuredContent = true
    )]
    [Description(
        "Checks meals you chose against the app's hard rules, saving nothing; call it before commit_week_plan. Give 1 to 21 meals as commit_week_plan takes them (day, recipeId, optional eaterIds), and optionally a time limit for some days. "
            + "For each meal it answers every fault with its kind, whether it is blocking or a warning, the eater and food or the minutes: "
            + "an allergy (blocking: commit_week_plan refuses the whole plan), a food an eater avoids, a recipe over that day's time limit, or a recipe an eater refused at their last two verdicts (warnings). "
            + "Read-only."
    )]
    public async Task<CallToolResult> ValidateWeekPlan(
        [Description("The meals to check, 1 to 21, as commit_week_plan takes them.")]
            IReadOnlyList<WeekMealEntry> meals,
        [Description(
            "The most minutes a recipe may take on some days. A day with no entry has no limit."
        )]
            IReadOnlyList<DayLimitEntry>? dayLimits = null,
        CancellationToken cancellationToken = default
    )
    {
        meals ??= [];
        List<ProposalPick> picks = [];
        for (var index = 0; index < meals.Count; index++)
        {
            var entry = meals[index];
            if (!DateOnly.TryParseExact(entry.Day?.Trim(), "yyyy-MM-dd", out var day))
                return McpReply.Error(
                    $"Meal {index + 1}: day must be a calendar date written yyyy-MM-dd."
                );
            if (!Guid.TryParse(entry.RecipeId, out var recipeId))
                return McpReply.Error(
                    $"Meal {index + 1}: recipeId is not a recipe id; use an id from search_recipes or propose_week_plan."
                );
            if (entry.EaterIds?.Any(e => !Guid.TryParse(e, out _)) == true)
                return McpReply.Error(
                    $"Meal {index + 1}: an eater id is not an id; use the ids get_week_plan gives."
                );
            picks.Add(
                new ProposalPick(
                    day,
                    recipeId,
                    EaterIds: entry.EaterIds?.Select(Guid.Parse).ToList(),
                    Leftovers: entry.Leftovers
                )
            );
        }

        List<PlanDayBudget> budgets = [];
        foreach (var limit in dayLimits ?? [])
        {
            if (!DateOnly.TryParseExact(limit.Day?.Trim(), "yyyy-MM-dd", out var limitDay))
                return McpReply.Error(
                    $"\"{limit.Day}\" is not a calendar date written yyyy-MM-dd."
                );
            budgets.Add(new PlanDayBudget(limitDay, limit.Minutes));
        }

        var checkedPlan = await bus.InvokeAsync<Result<IReadOnlyList<CheckedMeal>>>(
            new CheckMealPicks(http.HttpContext!.GetCaller(), picks, budgets, MaxMeals),
            cancellationToken
        );
        if (checkedPlan.IsSuccess)
            return PlanCheckReply.From(checkedPlan.Value);
        return checkedPlan.Errors[0] switch
        {
            ProposalPicksInvalid { Problem: ProposalPicksProblem.RecipeRepeated } => McpReply.Error(
                "A recipe can be given once per call, as commit_week_plan takes it."
            ),
            ProposalPicksInvalid => McpReply.Error($"A call takes 1 to {MaxMeals} meals."),
            ProposalBudgetInvalid => McpReply.Error("A day limit must be from 5 to 600 minutes."),
            ProposalDaysInvalid => McpReply.Error("Each day may have one limit."),
            NoSuchRecipe => McpReply.Error(
                "A recipe is not in this household; use ids from search_recipes or propose_week_plan."
            ),
            PlannedMealEatersInvalid => McpReply.Error(
                "A meal's eaterIds must be one or more different eaters of the household, from get_week_plan's eaterRefs; leave them out for everyone."
            ),
            var other => McpReply.Error(other.Message),
        };
    }

    [McpServerTool(
        Name = "commit_week_plan",
        Title = "Add meals to a week's plan",
        ReadOnly = false,
        Destructive = false,
        Idempotent = false,
        OpenWorld = false,
        OutputSchemaType = typeof(Outputs.WeekPlanCommitOutput),
        UseStructuredContent = true
    )]
    [Authorize(Policy = McpAccessPolicy.ChangeWeekPlan)]
    [Description(
        "Adds 1 to 21 recipe meals to the household's meal plan for one week, as ordinary meals at the end of their days, in one change that is all or nothing. "
            + "Each entry names a day of that week and a recipe, and may give a scale (exact, such as 1/2 or 1.5; default 1), who eats (eater ids from get_week_plan; default everyone) and a note. "
            + "An entry with leftovers true adds leftovers, not a recipe meal: its recipeId is the recipe of the meal they are of, which the week holds on that day or an earlier one or another entry adds (cook that one at scale 2). "
            + "If any entry cannot be added, nothing is added and the answer names each refused entry and why. "
            + "A meal whose eaters include someone allergic to a food in its recipe (as far as the catalogue recognises the lines) is refused, and the answer names the eater and the food; call validate_week_plan first to see this and the warnings. "
            + "On success it answers what was added and the week as it now stands, with any food a meal's eaters avoid, shown and never a reason to refuse. "
            + "It only adds: it never moves, changes or removes a meal, and a recipe may be added once per call. Add only what the person has agreed to; ask first when unsure."
    )]
    public async Task<CallToolResult> CommitWeekPlan(
        [Description("Any date in the week to add to, as yyyy-MM-dd.")] string date,
        [Description("The meals to add, 1 to 21.")] IReadOnlyList<WeekMealEntry> meals,
        CancellationToken cancellationToken = default
    )
    {
        if (!DateOnly.TryParseExact(date?.Trim(), "yyyy-MM-dd", out var anchor))
            return McpReply.Error(
                "date must be a calendar date written yyyy-MM-dd, such as 2026-12-14."
            );
        var monday = WeekPlanRules.GetMonday(anchor);
        meals ??= [];

        List<ProposalPick> picks = [];
        List<RefusedMealOutput> unreadable = [];
        for (var index = 0; index < meals.Count; index++)
        {
            var entry = meals[index];
            var eaters = new List<Guid>();
            var unreadableEaters = entry.EaterIds?.Any(e => !Guid.TryParse(e, out _)) == true;
            if (entry.EaterIds is not null && !unreadableEaters)
                eaters.AddRange(entry.EaterIds.Select(Guid.Parse));
            if (!DateOnly.TryParseExact(entry.Day?.Trim(), "yyyy-MM-dd", out var day))
                unreadable.Add(
                    new RefusedMealOutput(
                        index + 1,
                        entry.Day,
                        entry.RecipeId,
                        "day must be a calendar date written yyyy-MM-dd."
                    )
                );
            else if (!Guid.TryParse(entry.RecipeId, out var recipeId))
                unreadable.Add(
                    new RefusedMealOutput(
                        index + 1,
                        entry.Day,
                        entry.RecipeId,
                        "recipeId is not a recipe id; use an id from search_recipes or propose_week_plan."
                    )
                );
            else if (unreadableEaters)
                unreadable.Add(
                    new RefusedMealOutput(
                        index + 1,
                        entry.Day,
                        entry.RecipeId,
                        "an eater id is not an id; use the ids get_week_plan gives."
                    )
                );
            else
                picks.Add(
                    new ProposalPick(
                        day,
                        recipeId,
                        entry.Scale,
                        entry.EaterIds is null ? null : eaters,
                        entry.Note,
                        entry.Leftovers
                    )
                );
        }
        if (unreadable.Count > 0)
            return WeekPlanCommitReply.ReplyWithRefusals(unreadable);

        var added = await bus.InvokeAsync<Result<WeekPlanView>>(
            new AcceptWeekProposal(http.HttpContext!.GetCaller(), monday, picks, MaxMeals),
            cancellationToken
        );
        if (added.IsSuccess)
            return WeekPlanCommitReply.ReplyWithAddedMeals(picks, added.Value);
        return added.Errors[0] switch
        {
            ProposalPicksRefused refusal => WeekPlanCommitReply.ReplyWithRefusals([
                .. refusal.Refusals.Select(r =>
                    WeekPlanCommitReply.DescribeRefusedMeal(
                        r,
                        monday,
                        meals[r.Index].Day,
                        meals[r.Index].RecipeId
                    )
                ),
            ]),
            ProposalPicksInvalid { Problem: ProposalPicksProblem.RecipeRepeated } => McpReply.Error(
                "A recipe can be added once per call; send the same recipe again in a separate call. Nothing was added."
            ),
            ProposalPicksInvalid => McpReply.Error(
                $"A call takes 1 to {MaxMeals} meals; send the meals in smaller calls. Nothing was added."
            ),
            WeekInvalid => McpReply.Error(OutsideWeeks),
            var other => McpReply.Error(other.Message),
        };
    }
}
