using System.Text.Json;
using FluentResults;
using KungFood.Application.Planning;
using KungFood.Application.Recipes;
using KungFood.Domain.AccessTokens;
using KungFood.Domain.CookLog;
using KungFood.Domain.Eaters;
using KungFood.Domain.Foods;
using KungFood.Domain.Planning;
using KungFood.Domain.Recipes;
using KungFood.Kitchen;

namespace KungFood.Web.Tests;

/// <summary>
/// The planning tools of /mcp and nothing behind them: each answer a handler can give is stubbed at the bus (EdgeOnlySite). What proposing
/// and adding meals do is tested on Postgres, in KungFood.Integration.Tests/Planning.
/// </summary>
public class McpPlanningOverTheApi
{
    private static readonly DateOnly Monday = WeekPlanRules.GetMonday(new DateOnly(2090, 6, 4));

    private static readonly Guid Robin = Guid.NewGuid();

    private static string FormatDay(int fromMonday) =>
        Monday.AddDays(fromMonday).ToString("yyyy-MM-dd");

    private static object BuildMealEntry(string day, Guid recipe) =>
        new { day, recipeId = recipe.ToString() };

    private static PlannedMealView CreateMealView(int fromMonday, string title, Guid recipe) =>
        new(
            new PlannedMeal(
                Guid.NewGuid(),
                Monday.AddDays(fromMonday),
                0,
                PlannedMealKind.Recipe,
                recipe,
                title,
                new Rational(3, 2),
                [],
                "guests"
            ),
            title,
            false,
            [],
            true,
            [],
            recipe
        );

    private static WeekPlanView CreateWeekView(params PlannedMealView[] meals) =>
        new(Monday, [], meals, null);

    private static Task<McpAnswer> Commit(
        McpSite site,
        string token,
        object[] meals,
        string? date = null
    ) => site.CallAsync(token, "commit_week_plan", new { date = date ?? FormatDay(2), meals });

    private static Task<McpAnswer> Propose(McpSite site, string token, object? arguments = null) =>
        site.CallAsync(token, "propose_week_plan", arguments);

    [Test]
    public async Task Planning_context_is_listed_for_a_read_only_token_with_read_only_hints()
    {
        using var site = new McpSite();
        var token = site.IssueToken(AccessTokenPermissions.ReadOnly);

        var listed = await site.ListToolsAsync(token);

        var tool = listed
            .Result.GetProperty("tools")
            .EnumerateArray()
            .Single(t => t.GetProperty("name").GetString() == "get_planning_context");
        var hints = tool.GetProperty("annotations");
        await Assert
            .That(tool.GetProperty("title").GetString())
            .IsEqualTo("Read what a week's plan should weigh");
        await Assert.That(hints.GetProperty("readOnlyHint").GetBoolean()).IsTrue();
        await Assert.That(hints.GetProperty("destructiveHint").GetBoolean()).IsFalse();
        await Assert.That(hints.GetProperty("idempotentHint").GetBoolean()).IsTrue();
        await Assert.That(hints.GetProperty("openWorldHint").GetBoolean()).IsFalse();
        await Assert.That(tool.TryGetProperty("outputSchema", out _)).IsTrue();
    }

    [Test]
    public async Task Planning_context_asks_for_the_week_of_the_date_and_answers_what_the_planner_weighs()
    {
        using var site = new McpSite();
        var token = site.IssueToken(AccessTokenPermissions.ReadOnly);
        var dal = Guid.NewGuid();
        var peanut = new EaterFoodExclusion("peanut", FoodExclusionKind.Allergy)
        {
            FoodName = "Peanut",
        };
        site.Answer<GetPlanningContext>(
            Result.Ok(
                new PlanningContext(
                    Monday,
                    Monday.AddDays(2),
                    [Monday.AddDays(2), Monday.AddDays(4)],
                    [
                        new Eater(Robin, "Robin", Robin, [DietaryFlag.GlutenFree]),
                        new Eater(Guid.NewGuid(), "Sam", null, []) { FoodExclusions = [peanut] },
                    ],
                    [
                        new PlanningRecipe(
                            dal,
                            "Dal",
                            Monday.AddDays(-3),
                            [new PlanningVerdict(Robin, Verdict.Refused, Monday.AddDays(-3))],
                            [Robin]
                        ),
                    ],
                    5,
                    [new PlanningFood("spinach", "Spinach", true, Monday.AddDays(3))],
                    2,
                    [new RecipeTagCount("soup", 4)]
                )
            )
        );

        var answer = await site.CallAsync(
            token,
            "get_planning_context",
            new { date = FormatDay(3) }
        );

        var asked = site.FindSent<GetPlanningContext>().Single();
        await Assert.That(asked.Monday).IsEqualTo(Monday);
        await Assert.That(asked.Caller.HouseholdId).IsEqualTo(site.Household);
        await Assert.That(answer.IsToolError).IsFalse().Because(answer.Body);
        var week = answer.Structured.GetProperty("week");
        await Assert.That(week.GetProperty("monday").GetString()).IsEqualTo(FormatDay(0));
        await Assert.That(week.GetProperty("sunday").GetString()).IsEqualTo(FormatDay(6));
        await Assert.That(week.GetProperty("openDays").GetArrayLength()).IsEqualTo(2);
        var eaters = answer.Structured.GetProperty("eaters").EnumerateArray().ToList();
        await Assert.That(eaters[0].GetProperty("member").GetBoolean()).IsTrue();
        await Assert
            .That(eaters[0].GetProperty("dietaryFlags")[0].GetString())
            .IsEqualTo("gluten-free");
        await Assert
            .That(eaters[1].GetProperty("foods")[0].GetProperty("kind").GetString())
            .IsEqualTo("allergy");
        var recipe = answer.Structured.GetProperty("recipes")[0];
        await Assert.That(recipe.GetProperty("lastCookedOn").GetString()).IsEqualTo(FormatDay(-3));
        await Assert
            .That(recipe.GetProperty("verdicts")[0].GetProperty("verdict").GetString())
            .IsEqualTo("refused");
        await Assert.That(recipe.GetProperty("refusedTwiceBy")[0].GetGuid()).IsEqualTo(Robin);
        await Assert.That(answer.Structured.GetProperty("moreCooked").GetInt32()).IsEqualTo(5);
        var food = answer.Structured.GetProperty("pantry")[0];
        await Assert.That(food.GetProperty("low").GetBoolean()).IsTrue();
        await Assert.That(food.GetProperty("useBy").GetString()).IsEqualTo(FormatDay(3));
        await Assert.That(answer.Structured.GetProperty("morePantry").GetInt32()).IsEqualTo(2);
        await Assert
            .That(answer.Structured.GetProperty("tags")[0].GetProperty("recipes").GetInt32())
            .IsEqualTo(4);
        await Assert.That(answer.Text).Contains("REFUSED TWICE BY Robin");
    }

    [Test]
    public async Task Planning_context_refuses_a_date_that_is_not_a_calendar_date_and_asks_for_nothing()
    {
        using var site = new McpSite();
        var token = site.IssueToken(AccessTokenPermissions.ReadOnly);

        var answer = await site.CallAsync(
            token,
            "get_planning_context",
            new { date = "14/12/2026" }
        );

        await Assert.That(answer.IsToolError).IsTrue();
        await Assert
            .That(answer.Text)
            .Contains("date must be a calendar date written yyyy-MM-dd, such as 2026-12-14.");
        await Assert.That(site.FindSent<GetPlanningContext>()).IsEmpty();
    }

    [Test]
    public async Task Planning_context_names_the_years_a_plan_can_hold_for_a_week_outside_them()
    {
        using var site = new McpSite();
        var token = site.IssueToken(AccessTokenPermissions.ReadOnly);
        site.Answer<GetPlanningContext>(
            Result.Fail<PlanningContext>(new WeekInvalid(WeekProblem.OutOfRange))
        );

        var answer = await site.CallAsync(
            token,
            "get_planning_context",
            new { date = "1800-01-01" }
        );

        await Assert.That(answer.IsToolError).IsTrue();
        await Assert.That(answer.Text).Contains("1900 to 2999");
    }

    [Test]
    public async Task Propose_is_listed_for_a_read_only_token_with_read_only_hints()
    {
        using var site = new McpSite();
        var token = site.IssueToken(AccessTokenPermissions.ReadOnly);

        var listed = await site.ListToolsAsync(token);

        var tool = listed
            .Result.GetProperty("tools")
            .EnumerateArray()
            .Single(t => t.GetProperty("name").GetString() == "propose_week_plan");
        var hints = tool.GetProperty("annotations");
        await Assert.That(hints.GetProperty("readOnlyHint").GetBoolean()).IsTrue();
        await Assert.That(hints.GetProperty("destructiveHint").GetBoolean()).IsFalse();
        await Assert.That(hints.GetProperty("openWorldHint").GetBoolean()).IsFalse();
        await Assert.That(tool.GetProperty("description").GetString()).Contains("commit_week_plan");
    }

    [Test]
    public async Task Propose_asks_for_the_week_of_the_date_for_every_open_day_and_answers_the_picks_and_what_it_left_out()
    {
        using var site = new McpSite();
        var token = site.IssueToken(AccessTokenPermissions.ReadOnly);
        var dal = Guid.NewGuid();
        var chili = Guid.NewGuid();
        site.Answer<ProposeWeek>(
            Result.Ok(
                new WeekProposal(
                    [
                        new ProposedDay(
                            Monday,
                            new ProposedRecipe(dal, "Dal", ["Never cooked"]),
                            [new ProposedRecipe(chili, "Chili", [])],
                            [new ProposedEater(Robin, "Robin")],
                            30
                        ),
                        new ProposedDay(Monday.AddDays(1), null, [], [], null),
                    ],
                    2
                )
            )
        );

        var before = DateOnly.FromDateTime(DateTime.UtcNow);
        var answer = await Propose(site, token, new { date = FormatDay(3) });
        var after = DateOnly.FromDateTime(DateTime.UtcNow);

        var asked = site.FindSent<ProposeWeek>().Single();
        await Assert.That(asked.Monday).IsEqualTo(Monday);
        await Assert.That(asked.Days).IsNull();
        await Assert.That(asked.Without).IsEmpty();
        await Assert.That(asked.Caller.HouseholdId).IsEqualTo(site.Household);
        await Assert.That(asked.Today).IsGreaterThanOrEqualTo(before);
        await Assert.That(asked.Today).IsLessThanOrEqualTo(after);
        await Assert.That(answer.IsToolError).IsFalse().Because(answer.Body);
        await Assert
            .That(answer.Structured.GetProperty("week").GetString())
            .IsEqualTo(FormatDay(0));
        var days = answer.Structured.GetProperty("days").EnumerateArray().ToList();
        await Assert.That(days.Count).IsEqualTo(2);
        var pick = days[0].GetProperty("pick");
        await Assert.That(pick.GetProperty("id").GetGuid()).IsEqualTo(dal);
        await Assert.That(pick.GetProperty("title").GetString()).IsEqualTo("Dal");
        await Assert.That(pick.GetProperty("reasons")[0].GetString()).IsEqualTo("Never cooked");
        await Assert
            .That(days[0].GetProperty("alternates")[0].GetProperty("title").GetString())
            .IsEqualTo("Chili");
        await Assert.That(days[1].GetProperty("pick").ValueKind).IsEqualTo(JsonValueKind.Null);
        await Assert
            .That(days[0].GetProperty("eaters")[0].GetProperty("id").GetGuid())
            .IsEqualTo(Robin);
        await Assert.That(days[0].GetProperty("budgetMinutes").GetInt32()).IsEqualTo(30);
        await Assert.That(answer.Text).Contains(Robin.ToString()).And.Contains("up to 30 minutes");
        await Assert.That(answer.Structured.GetProperty("leftOut").GetInt32()).IsEqualTo(2);
        await Assert.That(answer.Text).Contains("Dal");
        await Assert.That(answer.Text).Contains("nothing has been planned");
    }

    [Test]
    public async Task Propose_for_named_days_passes_those_days_on_as_dates()
    {
        using var site = new McpSite();
        var token = site.IssueToken(AccessTokenPermissions.ReadOnly);
        site.Answer<ProposeWeek>(Result.Ok(new WeekProposal([])));

        var answer = await Propose(
            site,
            token,
            new { date = FormatDay(0), days = new[] { FormatDay(4), FormatDay(5) } }
        );

        var asked = site.FindSent<ProposeWeek>().Single();
        await Assert.That(asked.Days!).IsEquivalentTo([Monday.AddDays(4), Monday.AddDays(5)]);
        await Assert.That(answer.IsToolError).IsFalse();
        await Assert.That(answer.Text).Contains("no empty day left");
    }

    [Test]
    public async Task Propose_passes_each_nights_eaters_and_budget_on()
    {
        using var site = new McpSite();
        var token = site.IssueToken(AccessTokenPermissions.ReadOnly);
        site.Answer<ProposeWeek>(Result.Ok(new WeekProposal([])));

        var answer = await Propose(
            site,
            token,
            new
            {
                date = FormatDay(0),
                days = new[] { FormatDay(4), FormatDay(5) },
                nights = new object[]
                {
                    new
                    {
                        day = FormatDay(4),
                        eaterIds = new[] { Robin.ToString() },
                        budgetMinutes = 30,
                    },
                    new { day = FormatDay(5) },
                },
            }
        );

        var asked = site.FindSent<ProposeWeek>().Single();
        await Assert.That(answer.IsToolError).IsFalse();
        await Assert.That(asked.Nights!.Count).IsEqualTo(2);
        await Assert.That(asked.Nights[0].Day).IsEqualTo(Monday.AddDays(4));
        await Assert.That(asked.Nights[0].EaterIds!).IsEquivalentTo([Robin]);
        await Assert.That(asked.Nights[0].BudgetMinutes).IsEqualTo(30);
        await Assert.That(asked.Nights[1].EaterIds).IsNull();
        await Assert.That(asked.Nights[1].BudgetMinutes).IsNull();
    }

    [Test]
    public async Task Propose_turns_a_budget_or_eaters_the_planner_refuses_and_an_unreadable_night_into_tool_errors()
    {
        (IError Refusal, string Expected)[] refusals =
        [
            (new ProposalBudgetInvalid(5, 600), "5 to 600"),
            (new PlannedMealEatersInvalid(PlannedMealEatersProblem.Unknown), "eaterref"),
        ];
        foreach (var (refusal, expected) in refusals)
        {
            using var site = new McpSite();
            var token = site.IssueToken(AccessTokenPermissions.ReadOnly);
            site.Answer<ProposeWeek>(Result.Fail<WeekProposal>(refusal));

            var answer = await Propose(site, token, new { date = FormatDay(0) });

            await Assert.That(answer.IsToolError).IsTrue();
            await Assert.That(answer.Text.ToLowerInvariant()).Contains(expected);
        }

        using var unread = new McpSite();
        var badEater = await Propose(
            unread,
            unread.IssueToken(AccessTokenPermissions.ReadOnly),
            new { nights = new[] { new { day = FormatDay(1), eaterIds = new[] { "sam" } } } }
        );

        await Assert.That(badEater.IsToolError).IsTrue();
        await Assert.That(unread.FindSent<ProposeWeek>()).IsEmpty();
    }

    [Test]
    public async Task Propose_turns_each_refusal_of_the_days_or_the_week_into_a_tool_error_that_says_what_to_fix()
    {
        (IError Refusal, string Expected)[] refusals =
        [
            (new WeekInvalid(WeekProblem.OutOfRange), "1900 to 2999"),
            (new ProposalDaysInvalid(), "days must be 1 or more different days"),
            (new NoSuchRecipe(), "no recipe"),
        ];

        foreach (var (refusal, expected) in refusals)
        {
            using var site = new McpSite();
            var token = site.IssueToken(AccessTokenPermissions.ReadOnly);
            site.Answer<ProposeWeek>(Result.Fail<WeekProposal>(refusal));

            var answer = await Propose(site, token, new { date = FormatDay(0) });

            await Assert.That(answer.IsToolError).IsTrue();
            await Assert.That(answer.Text.ToLowerInvariant()).Contains(expected);
        }
    }

    [Test]
    [Arguments(null, PantryFirst.Off)]
    [Arguments("some", PantryFirst.Some)]
    [Arguments("most", PantryFirst.Most)]
    public async Task Propose_passes_how_much_to_prefer_the_pantry_on_and_absent_means_off(
        string? sent,
        PantryFirst expected
    )
    {
        using var site = new McpSite();
        var token = site.IssueToken(AccessTokenPermissions.ReadOnly);
        site.Answer<ProposeWeek>(Result.Ok(new WeekProposal([])));

        var answer = sent is null
            ? await Propose(site, token, new { date = FormatDay(0) })
            : await Propose(site, token, new { date = FormatDay(0), pantryFirst = sent });

        await Assert.That(site.FindSent<ProposeWeek>().Single().PantryFirst).IsEqualTo(expected);
        await Assert.That(answer.IsToolError).IsFalse().Because(answer.Body);
    }

    [Test]
    public async Task Propose_turns_a_pantry_setting_that_is_not_known_into_a_tool_error_that_names_the_choices()
    {
        using var site = new McpSite();
        var token = site.IssueToken(AccessTokenPermissions.ReadOnly);

        var answer = await Propose(site, token, new { date = FormatDay(0), pantryFirst = "lots" });

        await Assert.That(answer.IsToolError).IsTrue();
        await Assert.That(answer.Text).Contains("off, some or most");
        await Assert.That(site.FindSent<ProposeWeek>()).IsEmpty();
    }

    [Test]
    public async Task Propose_passes_kept_picks_and_leftovers_nights_on_and_answers_what_was_kept_and_what_is_leftovers()
    {
        using var site = new McpSite();
        var token = site.IssueToken(AccessTokenPermissions.ReadOnly);
        var dal = Guid.NewGuid();
        site.Answer<ProposeWeek>(
            Result.Ok(
                new WeekProposal([
                    new ProposedDay(
                        Monday.AddDays(4),
                        new ProposedRecipe(dal, "Dal", []),
                        [],
                        [],
                        null,
                        true,
                        2
                    ),
                    new ProposedDay(
                        Monday.AddDays(5),
                        null,
                        [],
                        [],
                        null,
                        Leftovers: new ProposedLeftovers(Monday.AddDays(4), dal, "Dal")
                    ),
                ])
            )
        );

        var answer = await Propose(
            site,
            token,
            new
            {
                date = FormatDay(0),
                days = new[] { FormatDay(4), FormatDay(5) },
                locked = new[] { new { day = FormatDay(4), recipeId = dal.ToString() } },
                leftoversNights = 1,
            }
        );

        var asked = site.FindSent<ProposeWeek>().Single();
        await Assert.That(asked.Locked!).IsEquivalentTo([new LockedPick(Monday.AddDays(4), dal)]);
        await Assert.That(asked.LeftoversNights).IsEqualTo(1);
        await Assert.That(answer.IsToolError).IsFalse().Because(answer.Body);
        var days = answer.Structured.GetProperty("days").EnumerateArray().ToList();
        await Assert.That(days[0].GetProperty("locked").GetBoolean()).IsTrue();
        await Assert.That(days[0].GetProperty("scale").GetInt32()).IsEqualTo(2);
        var of = days[1].GetProperty("leftovers");
        await Assert.That(of.GetProperty("sourceDate").GetString()).IsEqualTo(FormatDay(4));
        await Assert.That(of.GetProperty("id").GetGuid()).IsEqualTo(dal);
        await Assert.That(answer.Text).Contains("kept: Dal").And.Contains("leftovers of Dal");
    }

    [Test]
    public async Task Propose_passes_preferences_on_answers_each_with_whether_it_is_met_and_turns_a_bad_one_into_a_tool_error()
    {
        using var site = new McpSite();
        var token = site.IssueToken(AccessTokenPermissions.ReadOnly);
        var soup = new WeekPreference(PreferenceKind.Nights, MealKind.FromTag("Soup"), 1);
        site.Answer<ProposeWeek>(
            Result.Ok(new WeekProposal([], 0, [new PreferenceOutcome(soup, true, 1)]))
        );

        var answer = await Propose(
            site,
            token,
            new
            {
                date = FormatDay(0),
                preferences = new object[]
                {
                    new
                    {
                        kind = "nights",
                        meal = new { tag = "Soup" },
                        min = 1,
                    },
                    new
                    {
                        kind = "day",
                        meal = new { group = "seafood" },
                        day = FormatDay(4),
                    },
                    new { kind = "avoid-food", foodId = "mushroom" },
                },
            }
        );

        var asked = site.FindSent<ProposeWeek>().Single();
        await Assert
            .That(asked.Preferences!)
            .IsEquivalentTo([
                soup,
                new WeekPreference(
                    PreferenceKind.Day,
                    MealKind.FromGroup(FoodCategory.Seafood),
                    Day: Monday.AddDays(4)
                ),
                new WeekPreference(PreferenceKind.AvoidFood, FoodId: "mushroom"),
            ]);
        await Assert.That(answer.IsToolError).IsFalse().Because(answer.Body);
        var first = answer.Structured.GetProperty("preferences")[0];
        await Assert.That(first.GetProperty("kind").GetString()).IsEqualTo("nights");
        await Assert.That(first.GetProperty("met").GetBoolean()).IsTrue();
        await Assert.That(first.GetProperty("found").GetInt32()).IsEqualTo(1);
        await Assert.That(answer.Text).Contains("Preference met: Soup: at least 1 meal");

        using var unread = new McpSite();
        var bad = await Propose(
            unread,
            unread.IssueToken(AccessTokenPermissions.ReadOnly),
            new { preferences = new[] { new { kind = "wish" } } }
        );
        await Assert.That(bad.IsToolError).IsTrue();
        await Assert.That(unread.FindSent<ProposeWeek>()).IsEmpty();

        using var refused = new McpSite();
        refused.Answer<ProposeWeek>(
            Result.Fail<WeekProposal>(new ProposalPreferenceInvalid(PreferenceProblem.UnknownTag))
        );
        var unknown = await Propose(
            refused,
            refused.IssueToken(AccessTokenPermissions.ReadOnly),
            new { date = FormatDay(0) }
        );
        await Assert.That(unknown.IsToolError).IsTrue();
        await Assert.That(unknown.Text).Contains("tag");
    }

    [Test]
    public async Task Propose_turns_a_kept_pick_that_breaks_its_night_or_a_leftovers_count_it_refuses_into_tool_errors_that_say_what_to_fix()
    {
        var satay = new CheckedMeal(
            0,
            new PlanCheckMeal(Monday.AddDays(1), Guid.NewGuid(), []),
            "Satay",
            [new PlanFault(new NightFault(NightFaultKind.Allergy, Robin, "Robin", "peanut"), true)]
        );
        (IError Refusal, string Expected)[] refusals =
        [
            (new LockedPicksRefused([satay]), "satay on " + FormatDay(1)),
            (new ProposalLeftoversInvalid(2), "from 0 to 2"),
            (new ProposalLeftoversInvalid(0), "must be 0"),
            (new ProposalPicksInvalid(ProposalPicksProblem.RecipeRepeated), "locked recipe"),
        ];
        foreach (var (refusal, expected) in refusals)
        {
            using var site = new McpSite();
            var token = site.IssueToken(AccessTokenPermissions.ReadOnly);
            site.Answer<ProposeWeek>(Result.Fail<WeekProposal>(refusal));

            var answer = await Propose(site, token, new { date = FormatDay(0) });

            await Assert.That(answer.IsToolError).IsTrue();
            await Assert.That(answer.Text.ToLowerInvariant()).Contains(expected.ToLowerInvariant());
        }

        using var unread = new McpSite();
        var bad = await Propose(
            unread,
            unread.IssueToken(AccessTokenPermissions.ReadOnly),
            new { locked = new[] { new { day = FormatDay(1), recipeId = "dal" } } }
        );
        await Assert.That(bad.IsToolError).IsTrue();
        await Assert.That(unread.FindSent<ProposeWeek>()).IsEmpty();
    }

    [Test]
    public async Task Commit_and_validate_send_an_entrys_leftovers_flag_and_commit_names_leftovers_it_refuses()
    {
        using var site = new McpSite();
        var write = site.IssueToken(AccessTokenPermissions.ChangeWeekPlan);
        var dal = Guid.NewGuid();
        site.Answer<AcceptWeekProposal>(
            Result.Fail<WeekPlanView>(
                new ProposalPicksRefused([
                    new ProposalPickRefusal(0, new NoSuchPlannedMeal()),
                    new ProposalPickRefusal(1, new LeftoversBeforeSource(false)),
                ])
            )
        );
        site.Answer<CheckMealPicks>(Result.Ok<IReadOnlyList<CheckedMeal>>([]));

        var committed = await Commit(
            site,
            write,
            [
                new
                {
                    day = FormatDay(3),
                    recipeId = dal.ToString(),
                    leftovers = true,
                },
                new
                {
                    day = FormatDay(1),
                    recipeId = dal.ToString(),
                    leftovers = true,
                },
            ]
        );
        var checkedPlan = await site.CallAsync(
            write,
            "validate_week_plan",
            new
            {
                meals = new[]
                {
                    new
                    {
                        day = FormatDay(3),
                        recipeId = dal.ToString(),
                        leftovers = true,
                    },
                },
            }
        );

        await Assert
            .That(site.FindSent<AcceptWeekProposal>().Single().Picks.All(p => p.Leftovers))
            .IsTrue();
        await Assert
            .That(site.FindSent<CheckMealPicks>().Single().Picks.Single().Leftovers)
            .IsTrue();
        await Assert.That(checkedPlan.IsToolError).IsFalse().Because(checkedPlan.Body);
        var reasons = committed
            .Structured.GetProperty("refused")
            .EnumerateArray()
            .Select(r => r.GetProperty("reason").GetString()!)
            .ToList();
        await Assert.That(reasons[0]).Contains("holds none of that recipe");
        await Assert.That(reasons[1]).Contains("later day");
    }

    [Test]
    public async Task Propose_with_a_date_or_a_day_it_cannot_read_is_a_tool_error_and_asks_for_nothing()
    {
        using var site = new McpSite();
        var token = site.IssueToken(AccessTokenPermissions.ReadOnly);

        var unreadable = await Propose(site, token, new { date = "soon" });
        var badDay = await Propose(site, token, new { days = new[] { FormatDay(1), "tomorrow" } });

        await Assert.That(unreadable.IsToolError).IsTrue();
        await Assert.That(unreadable.Text).Contains("yyyy-MM-dd");
        await Assert.That(badDay.IsToolError).IsTrue();
        await Assert.That(badDay.Text).Contains("tomorrow");
        await Assert.That(site.FindSent<ProposeWeek>()).IsEmpty();
    }

    [Test]
    public async Task Commit_is_listed_for_a_planning_token_with_only_adding_hints()
    {
        using var site = new McpSite();
        var token = site.IssueToken(AccessTokenPermissions.ChangeWeekPlan);

        var listed = await site.ListToolsAsync(token);

        var tool = listed
            .Result.GetProperty("tools")
            .EnumerateArray()
            .Single(t => t.GetProperty("name").GetString() == "commit_week_plan");
        var hints = tool.GetProperty("annotations");
        await Assert.That(hints.GetProperty("readOnlyHint").GetBoolean()).IsFalse();
        await Assert.That(hints.GetProperty("destructiveHint").GetBoolean()).IsFalse();
        await Assert.That(hints.GetProperty("idempotentHint").GetBoolean()).IsFalse();
        await Assert.That(hints.GetProperty("openWorldHint").GetBoolean()).IsFalse();
        await Assert.That(tool.GetProperty("description").GetString()).Contains("never moves");
        await Assert.That(tool.TryGetProperty("outputSchema", out _)).IsTrue();
        var input = tool.GetProperty("inputSchema").ToString();
        await Assert
            .That(input)
            .Contains("\"meals\"")
            .And.Contains("\"eaterIds\"")
            .And.Contains("\"scale\"");
    }

    [Test]
    [Arguments(AccessTokenPermissions.ReadOnly)]
    [Arguments(AccessTokenPermissions.ChangeShoppingList)]
    public async Task A_token_without_the_planning_permission_that_calls_commit_anyway_is_refused_and_nothing_is_sent(
        AccessTokenPermissions permissions
    )
    {
        using var site = new McpSite();
        var token = site.IssueToken(permissions);

        var answer = await Commit(site, token, [BuildMealEntry(FormatDay(1), Guid.NewGuid())]);

        await Assert
            .That(answer.Message!.Value.GetProperty("error").GetProperty("code").GetInt32())
            .IsEqualTo(-32600);
        await Assert.That(site.FindSent<AcceptWeekProposal>()).IsEmpty();
    }

    [Test]
    public async Task Commit_sends_the_meals_as_picks_of_the_week_of_the_date_and_answers_what_was_added_and_the_week()
    {
        using var site = new McpSite();
        var token = site.IssueToken(AccessTokenPermissions.ChangeWeekPlan);
        var dal = Guid.NewGuid();
        var chili = Guid.NewGuid();
        var eater = Guid.NewGuid();
        site.Answer<AcceptWeekProposal>(
            Result.Ok(
                CreateWeekView(CreateMealView(1, "Dal", dal), CreateMealView(3, "Chili", chili))
            )
        );

        var answer = await Commit(
            site,
            token,
            [
                new
                {
                    day = FormatDay(1),
                    recipeId = dal.ToString(),
                    scale = "3/2",
                    eaterIds = new[] { eater.ToString() },
                    note = "guests",
                },
                BuildMealEntry(FormatDay(3), chili),
            ]
        );

        var asked = site.FindSent<AcceptWeekProposal>().Single();
        await Assert.That(asked.Monday).IsEqualTo(Monday);
        await Assert.That(asked.MaxPicks).IsEqualTo(21);
        await Assert.That(asked.Caller.HouseholdId).IsEqualTo(site.Household);
        await Assert.That(asked.Picks.Count).IsEqualTo(2);
        await Assert.That(asked.Picks[0].Day).IsEqualTo(Monday.AddDays(1));
        await Assert.That(asked.Picks[0].RecipeId).IsEqualTo(dal);
        await Assert.That(asked.Picks[0].Scale).IsEqualTo("3/2");
        await Assert.That(asked.Picks[0].EaterIds!).IsEquivalentTo([eater]);
        await Assert.That(asked.Picks[0].Note).IsEqualTo("guests");
        await Assert.That(asked.Picks[1].RecipeId).IsEqualTo(chili);
        await Assert.That(asked.Picks[1].Scale).IsNull();
        await Assert.That(asked.Picks[1].EaterIds).IsNull();
        await Assert.That(asked.Picks[1].Note).IsNull();
        await Assert.That(answer.IsToolError).IsFalse().Because(answer.Body);
        await Assert.That(answer.Structured.GetProperty("added").GetBoolean()).IsTrue();
        await Assert.That(answer.Structured.GetProperty("meals").GetArrayLength()).IsEqualTo(2);
        await Assert
            .That(answer.Structured.GetProperty("meals")[0].GetProperty("title").GetString())
            .IsEqualTo("Dal");
        var meal = answer
            .Structured.GetProperty("week")
            .GetProperty("days")[1]
            .GetProperty("meals")[0];
        await Assert.That(meal.GetProperty("scale").GetString()).IsEqualTo("3/2");
        await Assert.That(meal.GetProperty("note").GetString()).IsEqualTo("guests");
        await Assert.That(meal.TryGetProperty("foodConflicts", out _)).IsTrue();
        await Assert.That(answer.Text).Contains("Added 2 meal").And.Contains("Dal");
    }

    [Test]
    public async Task Commit_answers_each_refused_entry_with_its_reason_and_adds_nothing()
    {
        using var site = new McpSite();
        var token = site.IssueToken(AccessTokenPermissions.ChangeWeekPlan);
        site.Answer<AcceptWeekProposal>(
            Result.Fail<WeekPlanView>(
                new ProposalPicksRefused([
                    new ProposalPickRefusal(1, new NoSuchRecipe()),
                    new ProposalPickRefusal(2, new PlannedMealScaleInvalid(100)),
                    new ProposalPickRefusal(3, new PlannedPlaceInvalid(true)),
                    new ProposalPickRefusal(
                        4,
                        new PlannedMealEatersInvalid(PlannedMealEatersProblem.Unknown)
                    ),
                    new ProposalPickRefusal(5, new PlannedMealNoteTooLong(200)),
                    new ProposalPickRefusal(6, new PlanDayFull(10)),
                ])
            )
        );
        var recipe = Guid.NewGuid();

        var answer = await Commit(
            site,
            token,
            [.. Enumerable.Range(0, 7).Select(i => BuildMealEntry(FormatDay(i), recipe))]
        );

        await Assert.That(answer.IsToolError).IsFalse().Because(answer.Body);
        await Assert.That(answer.Structured.GetProperty("added").GetBoolean()).IsFalse();
        var refused = answer.Structured.GetProperty("refused").EnumerateArray().ToList();
        await Assert
            .That(refused.Select(r => r.GetProperty("entry").GetInt32()))
            .IsEquivalentTo([2, 3, 4, 5, 6, 7]);
        var reasons = refused.Select(r => r.GetProperty("reason").GetString()!).ToList();
        await Assert.That(reasons[0]).Contains("no recipe");
        await Assert.That(reasons[1]).Contains("scale");
        await Assert.That(reasons[2]).Contains("not in the week");
        await Assert.That(reasons[3]).Contains("eater");
        await Assert.That(reasons[4]).Contains("200 characters");
        await Assert.That(reasons[5]).Contains("most meals");
        await Assert.That(refused[0].GetProperty("day").GetString()).IsEqualTo(FormatDay(1));
        await Assert
            .That(refused[0].GetProperty("recipeId").GetString())
            .IsEqualTo(recipe.ToString());
        await Assert.That(answer.Text).Contains("Nothing was added");
    }

    [Test]
    public async Task Commit_reads_nothing_it_cannot_parse_names_those_entries_and_sends_nothing()
    {
        using var site = new McpSite();
        var token = site.IssueToken(AccessTokenPermissions.ChangeWeekPlan);
        var dal = Guid.NewGuid();

        var answer = await Commit(
            site,
            token,
            [
                BuildMealEntry(FormatDay(1), dal),
                new { day = "tomorrow", recipeId = dal.ToString() },
                new { day = FormatDay(2), recipeId = "dal" },
                new
                {
                    day = FormatDay(2),
                    recipeId = dal.ToString(),
                    eaterIds = new[] { "robin" },
                },
            ]
        );

        await Assert.That(answer.Structured.GetProperty("added").GetBoolean()).IsFalse();
        await Assert
            .That(
                answer
                    .Structured.GetProperty("refused")
                    .EnumerateArray()
                    .Select(r => r.GetProperty("entry").GetInt32())
            )
            .IsEquivalentTo([2, 3, 4]);
        await Assert.That(site.FindSent<AcceptWeekProposal>()).IsEmpty();
    }

    [Test]
    public async Task A_date_the_call_cannot_read_is_a_tool_error_and_sends_nothing()
    {
        using var site = new McpSite();
        var token = site.IssueToken(AccessTokenPermissions.ChangeWeekPlan);

        var answer = await Commit(
            site,
            token,
            [BuildMealEntry(FormatDay(1), Guid.NewGuid())],
            date: "monday"
        );

        await Assert.That(answer.IsToolError).IsTrue();
        await Assert.That(answer.Text).Contains("yyyy-MM-dd");
        await Assert.That(site.FindSent<AcceptWeekProposal>()).IsEmpty();
    }

    [Test]
    [Arguments(ProposalPicksProblem.Empty, "1 to 21")]
    [Arguments(ProposalPicksProblem.TooMany, "21")]
    [Arguments(ProposalPicksProblem.RecipeRepeated, "once per call")]
    public async Task A_call_the_app_refuses_as_a_whole_is_a_tool_error_that_says_nothing_was_added(
        ProposalPicksProblem problem,
        string expected
    )
    {
        using var site = new McpSite();
        var token = site.IssueToken(AccessTokenPermissions.ChangeWeekPlan);
        site.Answer<AcceptWeekProposal>(
            Result.Fail<WeekPlanView>(new ProposalPicksInvalid(problem))
        );

        var answer = await Commit(site, token, [BuildMealEntry(FormatDay(1), Guid.NewGuid())]);

        await Assert.That(answer.IsToolError).IsTrue().Because(answer.Body);
        await Assert.That(answer.Text).Contains(expected);
        await Assert.That(answer.Text).Contains("Nothing was added");
    }

    [Test]
    public async Task A_week_the_plan_cannot_hold_is_a_tool_error_that_names_the_years()
    {
        using var site = new McpSite();
        var token = site.IssueToken(AccessTokenPermissions.ChangeWeekPlan);
        site.Answer<AcceptWeekProposal>(
            Result.Fail<WeekPlanView>(new WeekInvalid(WeekProblem.OutOfRange))
        );

        var answer = await Commit(
            site,
            token,
            [BuildMealEntry("1800-01-01", Guid.NewGuid())],
            "1800-01-01"
        );

        await Assert.That(answer.IsToolError).IsTrue();
        await Assert.That(answer.Text).Contains("1900 to 2999");
    }

    [Test]
    public async Task Validate_is_listed_for_a_read_only_token_with_read_only_hints_and_says_to_call_it_before_commit()
    {
        using var site = new McpSite();
        var token = site.IssueToken(AccessTokenPermissions.ReadOnly);

        var listed = await site.ListToolsAsync(token);

        var tool = listed
            .Result.GetProperty("tools")
            .EnumerateArray()
            .Single(t => t.GetProperty("name").GetString() == "validate_week_plan");
        await Assert
            .That(tool.GetProperty("annotations").GetProperty("readOnlyHint").GetBoolean())
            .IsTrue();
        await Assert
            .That(tool.GetProperty("description").GetString())
            .Contains("before commit_week_plan");
    }

    [Test]
    public async Task Validate_answers_every_fault_with_its_kind_blocking_or_warning_eater_food_and_minutes_and_sends_the_days_and_limits()
    {
        using var site = new McpSite();
        var token = site.IssueToken(AccessTokenPermissions.ReadOnly);
        var satay = Guid.NewGuid();
        var roast = Guid.NewGuid();
        PlanCheckMeal CreatePlanCheckMeal(int day, Guid recipe) =>
            new(Monday.AddDays(day), recipe, []);
        site.Answer<CheckMealPicks>(
            Result.Ok<IReadOnlyList<CheckedMeal>>([
                new CheckedMeal(
                    0,
                    CreatePlanCheckMeal(0, satay),
                    "Satay",
                    [
                        new PlanFault(
                            new NightFault(NightFaultKind.Allergy, Robin, "Robin", "peanut"),
                            true
                        ),
                    ]
                ),
                new CheckedMeal(
                    1,
                    CreatePlanCheckMeal(1, roast),
                    "Roast",
                    [
                        new PlanFault(
                            new NightFault(
                                NightFaultKind.OverTime,
                                Minutes: 120,
                                BudgetMinutes: 45
                            ),
                            false
                        ),
                    ]
                ),
            ])
        );

        var answer = await site.CallAsync(
            token,
            "validate_week_plan",
            new
            {
                meals = new[]
                {
                    BuildMealEntry(FormatDay(0), satay),
                    BuildMealEntry(FormatDay(1), roast),
                },
                dayLimits = new[] { new { day = FormatDay(1), minutes = 45 } },
            }
        );

        await Assert.That(answer.IsToolError).IsFalse().Because(answer.Body);
        var sent = site.FindSent<CheckMealPicks>().Single();
        await Assert.That(sent.Picks.Select(p => p.RecipeId)).IsEquivalentTo([satay, roast]);
        await Assert.That(sent.Budgets).IsEquivalentTo([new PlanDayBudget(Monday.AddDays(1), 45)]);
        await Assert.That(answer.Structured.GetProperty("wouldBeRefused").GetBoolean()).IsTrue();
        var first = answer.Structured.GetProperty("meals")[0].GetProperty("faults")[0];
        await Assert.That(first.GetProperty("kind").GetString()).IsEqualTo("allergy");
        await Assert.That(first.GetProperty("blocking").GetBoolean()).IsTrue();
        await Assert.That(first.GetProperty("eater").GetString()).IsEqualTo("Robin");
        await Assert.That(first.GetProperty("food").GetString()).IsEqualTo("peanut");
        var second = answer.Structured.GetProperty("meals")[1].GetProperty("faults")[0];
        await Assert.That(second.GetProperty("kind").GetString()).IsEqualTo("over-time");
        await Assert.That(second.GetProperty("blocking").GetBoolean()).IsFalse();
        await Assert.That(second.GetProperty("minutes").GetInt32()).IsEqualTo(120);
        await Assert.That(second.GetProperty("limitMinutes").GetInt32()).IsEqualTo(45);
        await Assert
            .That(answer.Text)
            .Contains("Robin is allergic to peanut")
            .And.Contains("Nothing was saved");
    }

    [Test]
    public async Task Validate_with_no_fault_says_none_was_found()
    {
        using var site = new McpSite();
        var token = site.IssueToken(AccessTokenPermissions.ReadOnly);
        var dal = Guid.NewGuid();
        site.Answer<CheckMealPicks>(
            Result.Ok<IReadOnlyList<CheckedMeal>>([
                new CheckedMeal(0, new PlanCheckMeal(Monday, dal, []), "Dal", []),
            ])
        );

        var answer = await site.CallAsync(
            token,
            "validate_week_plan",
            new { meals = new[] { BuildMealEntry(FormatDay(0), dal) } }
        );

        await Assert.That(answer.Structured.GetProperty("wouldBeRefused").GetBoolean()).IsFalse();
        await Assert.That(answer.Text).Contains("No fault was found.");
    }

    [Test]
    public async Task Commit_names_each_meal_refused_for_an_allergy_with_the_eater_and_the_food()
    {
        using var site = new McpSite();
        var token = site.IssueToken(AccessTokenPermissions.ChangeWeekPlan);
        var satay = Guid.NewGuid();
        site.Answer<AcceptWeekProposal>(
            Result.Fail<WeekPlanView>(
                new ProposalPicksRefused([
                    new ProposalPickRefusal(
                        0,
                        new PickHasAllergyConflict(
                            new CheckedMeal(
                                0,
                                new PlanCheckMeal(Monday, satay, []),
                                "Satay",
                                [
                                    new PlanFault(
                                        new NightFault(
                                            NightFaultKind.Allergy,
                                            Robin,
                                            "Robin",
                                            "peanut"
                                        ),
                                        true
                                    ),
                                ]
                            )
                        )
                    ),
                ])
            )
        );

        var answer = await Commit(site, token, [BuildMealEntry(FormatDay(0), satay)]);

        await Assert.That(answer.Structured.GetProperty("added").GetBoolean()).IsFalse();
        var reason = answer.Structured.GetProperty("refused")[0].GetProperty("reason").GetString();
        await Assert.That(reason).Contains("Robin is allergic to peanut").And.Contains("Satay");
        await Assert.That(answer.Text).Contains("Nothing was added");
    }
}
