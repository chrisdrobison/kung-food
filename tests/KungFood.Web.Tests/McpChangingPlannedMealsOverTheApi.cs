using System.Globalization;
using FluentResults;
using KungFood.Application.Planning;
using KungFood.Domain.AccessTokens;
using KungFood.Domain.Eaters;
using KungFood.Domain.Planning;
using KungFood.Kitchen;

namespace KungFood.Web.Tests;

/// <summary>
/// The tool of /mcp that changes planned meals and nothing behind it: each answer the handler can give is stubbed at the bus
/// (EdgeOnlySite). What it keeps is tested on Postgres, in KungFood.Integration.Tests/Planning.
/// </summary>
public class McpChangingPlannedMealsOverTheApi
{
    private const string Tool = "update_week_plan";

    private static readonly DateOnly Monday = WeekPlanRules.GetMonday(new DateOnly(2090, 6, 4));
    private static readonly Eater Robin = new(Guid.NewGuid(), "Robin", null, []);
    private static readonly Eater Sam = new(Guid.NewGuid(), "Sam", null, []);

    private static string FormatDay(int fromMonday) =>
        Monday.AddDays(fromMonday).ToString("yyyy-MM-dd");

    private static PlannedMeal CreateMeal(int day, Guid? recipe = null, string title = "Dal") =>
        new(
            Guid.NewGuid(),
            Monday.AddDays(day),
            0,
            PlannedMealKind.Recipe,
            recipe ?? Guid.NewGuid(),
            title,
            Rational.One,
            [Robin.Id, Sam.Id],
            null
        );

    private static PlannedMealView CreateView(PlannedMeal meal, bool gone = false) =>
        new(
            meal,
            meal.RecipeTitle,
            gone,
            meal.EaterIds,
            meal.EaterIds.Count == 2,
            [],
            meal.RecipeId
        );

    private static WeekPlanView CreateWeek(params PlannedMeal[] meals) =>
        new(Monday, [Robin, Sam], [.. meals.Select(m => CreateView(m))], null);

    private static WeekPlanUpdate CreateApplied(
        WeekPlanView before,
        WeekPlanView week,
        params PlannedMealOutcome[] outcomes
    ) => new(true, outcomes, [], before, week, new Dictionary<Guid, IReadOnlyList<Guid>>());

    private static McpSite CreateSite(out string token)
    {
        var site = new McpSite();
        token = site.IssueToken(AccessTokenPermissions.ChangePlannedMeals);
        return site;
    }

    [Test]
    public async Task It_is_listed_with_its_hints_and_inputs()
    {
        using var site = CreateSite(out var token);

        var listed = await site.ListToolsAsync(token);

        var tools = listed.Result.GetProperty("tools").EnumerateArray().ToList();
        var tool = tools.Single(t => t.GetProperty("name").GetString() == Tool);
        var hints = tool.GetProperty("annotations");
        await Assert
            .That(tool.GetProperty("title").GetString())
            .IsEqualTo("Change a week's planned meals");
        await Assert.That(hints.GetProperty("readOnlyHint").GetBoolean()).IsFalse();
        await Assert.That(hints.GetProperty("destructiveHint").GetBoolean()).IsTrue();
        await Assert.That(hints.GetProperty("idempotentHint").GetBoolean()).IsFalse();
        await Assert.That(hints.GetProperty("openWorldHint").GetBoolean()).IsFalse();
        await Assert.That(tool.TryGetProperty("outputSchema", out _)).IsTrue();
        await Assert
            .That(tool.GetProperty("inputSchema").ToString())
            .Contains("\"date\"")
            .And.Contains("\"changes\"")
            .And.Contains("\"removeMealIds\"")
            .And.Contains("\"confirm\"")
            .And.Contains("\"mealId\"")
            .And.Contains("\"eaterIds\"");
        await Assert
            .That(tools.Select(t => t.GetProperty("name").GetString()!))
            .DoesNotContain("commit_week_plan");
    }

    [Test]
    public async Task It_sends_the_monday_of_the_date_the_changes_as_given_the_removals_and_the_confirmation()
    {
        using var site = CreateSite(out var token);
        var week = CreateWeek();
        site.Answer<UpdateWeekPlan>(Result.Ok(CreateApplied(week, week)));
        var meal = Guid.NewGuid();
        var gone = Guid.NewGuid();

        await site.CallAsync(
            token,
            Tool,
            new
            {
                date = FormatDay(3),
                changes = new object[]
                {
                    new
                    {
                        mealId = meal.ToString(),
                        day = FormatDay(4),
                        scale = "3/2",
                        eaterIds = new[] { Robin.Id.ToString() },
                        note = "",
                    },
                    new { mealId = meal.ToString() },
                },
                removeMealIds = new[] { gone.ToString() },
                confirm = true,
            }
        );
        await site.CallAsync(
            token,
            Tool,
            new { date = FormatDay(3), removeMealIds = new[] { gone.ToString() } }
        );

        var sent = site.FindSent<UpdateWeekPlan>();
        await Assert.That(sent[0].Caller.HouseholdId).IsEqualTo(site.Household);
        await Assert.That(sent[0].Monday).IsEqualTo(Monday);
        await Assert.That(sent[0].Today).IsEqualTo(DateOnly.FromDateTime(DateTime.UtcNow));
        var change = sent[0].Changes[0];
        await Assert.That(change.MealId).IsEqualTo(meal);
        await Assert.That(change.Day).IsEqualTo(Monday.AddDays(4));
        await Assert.That(change.Scale).IsEqualTo("3/2");
        await Assert.That(change.EaterIds!).IsEquivalentTo([Robin.Id]);
        await Assert.That(change.Note).IsEqualTo("");
        await Assert.That(sent[0].Changes[1]).IsEqualTo(new PlannedMealChange(meal));
        await Assert.That(sent[0].RemoveMealIds).IsEquivalentTo([gone]);
        await Assert.That(sent[0].Confirm).IsTrue();
        await Assert.That(sent[1].Changes).IsEmpty();
        await Assert.That(sent[1].Confirm).IsFalse();
    }

    [Test]
    public async Task It_answers_what_became_of_each_meal_in_plain_words_and_the_week()
    {
        using var site = CreateSite(out var token);
        var moved = CreateMeal(1) with { Note = "soak" };
        var same = CreateMeal(2, title: "Pie");
        var removed = CreateMeal(4, title: "Soup");
        var eatingOut = new PlannedMeal(
            Guid.NewGuid(),
            Monday.AddDays(5),
            0,
            PlannedMealKind.EatingOut,
            null,
            null,
            Rational.One,
            [Sam.Id],
            null
        );
        var after = moved with
        {
            Day = Monday.AddDays(3),
            Scale = new Rational(3, 2),
            EaterIds = [Robin.Id],
            Note = null,
        };
        var eatingOutAfter = eatingOut with { EaterIds = [Robin.Id, Sam.Id], Note = "Thai" };
        site.Answer<UpdateWeekPlan>(
            Result.Ok(
                CreateApplied(
                    CreateWeek(moved, same, removed, eatingOut),
                    CreateWeek(after, same, eatingOutAfter),
                    new(moved, after),
                    new(same, same),
                    new(eatingOut, eatingOutAfter),
                    new(removed, null)
                )
            )
        );

        var answer = await site.CallAsync(
            token,
            Tool,
            new
            {
                date = FormatDay(0),
                removeMealIds = new[] { removed.Id },
                confirm = true,
            }
        );

        await Assert.That(answer.IsToolError).IsFalse().Because(answer.Body);
        var output = answer.Structured;
        await Assert.That(output.GetProperty("changed").GetBoolean()).IsTrue();
        await Assert.That(output.GetProperty("needsConfirmation").GetBoolean()).IsFalse();
        await Assert.That(output.GetProperty("refused").GetArrayLength()).IsEqualTo(0);
        await Assert
            .That(output.GetProperty("week").GetProperty("week").GetString())
            .IsEqualTo(FormatDay(0));
        var meals = output.GetProperty("meals").EnumerateArray().ToList();
        await Assert
            .That(meals.Select(m => m.GetProperty("result").GetString()!))
            .IsEquivalentTo(["changed", "unchanged", "changed", "removed"]);
        await Assert.That(meals[0].GetProperty("mealId").GetGuid()).IsEqualTo(moved.Id);
        await Assert.That(meals[0].GetProperty("title").GetString()).IsEqualTo("Dal");
        await Assert
            .That(meals[0].GetProperty("message").GetString())
            .IsEqualTo(
                $"Moved from Tuesday {FormatDay(1)} to Thursday {FormatDay(3)}; scale 1 to 3/2; for Robin; note removed."
            );
        await Assert.That(meals[2].GetProperty("title").GetString()).IsEqualTo("Eating out");
        await Assert
            .That(meals[2].GetProperty("message").GetString())
            .IsEqualTo("For everyone; note now \"Thai\".");
        await Assert
            .That(meals[3].GetProperty("message").GetString())
            .IsEqualTo($"Removed from Friday {FormatDay(4)}.");
        await Assert
            .That(meals.Any(m => m.GetProperty("shoppingListOutOfStep").GetBoolean()))
            .IsFalse();
        await Assert
            .That(answer.Text)
            .Contains($"Dal: Moved from Tuesday {FormatDay(1)}")
            .And.Contains($"Week of {FormatDay(0)}")
            .And.DoesNotContain("shopping list, which");
    }

    [Test]
    public async Task For_meals_put_on_the_shopping_list_it_says_the_list_was_not_changed_and_what_to_do()
    {
        using var site = CreateSite(out var token);
        var recipe = Guid.NewGuid();
        var rescaled = CreateMeal(1, title: "Bread") with { ShoppedScale = Rational.One };
        var removed = CreateMeal(2, recipe) with { ShoppedScale = Rational.One };
        var other = CreateMeal(3, recipe) with { ShoppedScale = Rational.One };
        var alone = CreateMeal(4, title: "Soup") with { ShoppedScale = Rational.One };
        var doubled = rescaled with { Scale = new Rational(2) };
        var halved = other with { Scale = new Rational(1, 2) };
        var another = Guid.NewGuid();
        site.Answer<UpdateWeekPlan>(
            Result.Ok(
                CreateApplied(
                    CreateWeek(rescaled, removed, other, alone),
                    CreateWeek(doubled, halved),
                    new(rescaled, doubled),
                    new(removed, null),
                    new(other, halved),
                    new(alone, null)
                ) with
                {
                    StillToCook = new Dictionary<Guid, IReadOnlyList<Guid>>
                    {
                        [rescaled.RecipeId!.Value] = [rescaled.Id],
                        [recipe] = [other.Id, another],
                        [alone.RecipeId!.Value] = [],
                    },
                }
            )
        );

        var answer = await site.CallAsync(
            token,
            Tool,
            new
            {
                date = FormatDay(3),
                removeMealIds = new[] { alone.Id },
                confirm = true,
            }
        );

        var messages = answer
            .Structured.GetProperty("meals")
            .EnumerateArray()
            .Select(m =>
                (
                    OutOfStep: m.GetProperty("shoppingListOutOfStep").GetBoolean(),
                    Message: m.GetProperty("message").GetString()!
                )
            )
            .ToList();
        var today = DateTime.UtcNow.ToString("dddd yyyy-MM-dd", CultureInfo.InvariantCulture);
        await Assert.That(messages.All(m => m.OutOfStep)).IsTrue();
        await Assert
            .That(messages[0].Message)
            .Contains(
                "put on the shopping list, which was not changed: read it with get_shopping_list and ask the person before changing it."
            )
            .And.Contains(
                $"add_week_to_shopping_list with date {FormatDay(0)} and mealIds {rescaled.Id} sets the recipe's amounts to its meals in that week still to cook from {today} on, and puts back what was already bought."
            );
        await Assert
            .That(messages[1].Message)
            .Contains($"mealIds {other.Id}, {another} sets the recipe's amounts");
        await Assert.That(messages[2].Message).DoesNotContain("add_week_to_shopping_list");
        await Assert
            .That(messages[3].Message)
            .Contains(
                $"add_week_to_shopping_list has no meal of the recipe in that week to add again from {today} on, so its items may no longer be needed; an item can also hold amounts for another recipe or typed by hand."
            );
        await Assert.That(answer.Text).Contains($"mealIds {rescaled.Id}");
    }

    [Test]
    public async Task A_removal_not_yet_confirmed_says_what_would_go_and_to_ask_the_person()
    {
        using var site = CreateSite(out var token);
        var dal = CreateMeal(1);
        var leftovers = new PlannedMeal(
            Guid.NewGuid(),
            Monday.AddDays(2),
            0,
            PlannedMealKind.Leftovers,
            null,
            null,
            Rational.One,
            [Sam.Id],
            null,
            dal.Id
        );
        var week = new WeekPlanView(
            Monday,
            [Robin, Sam],
            [CreateView(dal), new(leftovers, "Dal", false, [Sam.Id], false, [], dal.RecipeId)],
            null
        );
        site.Answer<UpdateWeekPlan>(
            Result.Ok(
                new WeekPlanUpdate(
                    false,
                    [],
                    [dal, leftovers],
                    week,
                    week,
                    new Dictionary<Guid, IReadOnlyList<Guid>>()
                )
            )
        );

        var answer = await site.CallAsync(
            token,
            Tool,
            new { date = FormatDay(0), removeMealIds = new[] { dal.Id } }
        );

        await Assert.That(answer.IsToolError).IsFalse().Because(answer.Body);
        var output = answer.Structured;
        await Assert.That(output.GetProperty("changed").GetBoolean()).IsFalse();
        await Assert.That(output.GetProperty("needsConfirmation").GetBoolean()).IsTrue();
        await Assert.That(output.GetProperty("meals").GetArrayLength()).IsEqualTo(0);
        var gone = output.GetProperty("wouldRemove").EnumerateArray().ToList();
        await Assert
            .That(gone.Select(m => m.GetProperty("title").GetString()!))
            .IsEquivalentTo(["Dal", "Leftovers of Dal"]);
        await Assert.That(gone[0].GetProperty("mealId").GetGuid()).IsEqualTo(dal.Id);
        await Assert.That(gone[0].GetProperty("day").GetString()).IsEqualTo(FormatDay(1));
        await Assert
            .That(answer.Text)
            .StartsWith("Nothing was changed:")
            .And.Contains($"Leftovers of Dal on Wednesday {FormatDay(2)}")
            .And.Contains("Ask the person")
            .And.Contains("send the same call again with confirm true");
    }

    [Test]
    public async Task It_calls_a_custom_meal_by_its_title_and_unlinked_leftovers_just_leftovers()
    {
        using var site = CreateSite(out var token);
        var custom = CreateMeal(1) with
        {
            Kind = PlannedMealKind.Custom,
            RecipeId = null,
            RecipeTitle = null,
            CustomTitle = "Frozen pizza",
        };
        var leftovers = CreateMeal(2) with
        {
            Kind = PlannedMealKind.Leftovers,
            RecipeId = null,
            RecipeTitle = null,
        };
        var week = new WeekPlanView(
            Monday,
            [Robin, Sam],
            [
                new(custom, "Frozen pizza", false, custom.EaterIds, true, []),
                new(leftovers, null, false, leftovers.EaterIds, true, []),
            ],
            null
        );
        site.Answer<UpdateWeekPlan>(
            Result.Ok(
                new WeekPlanUpdate(
                    false,
                    [],
                    [custom, leftovers],
                    week,
                    week,
                    new Dictionary<Guid, IReadOnlyList<Guid>>()
                )
            )
        );

        var answer = await site.CallAsync(
            token,
            Tool,
            new { date = FormatDay(0), removeMealIds = new[] { custom.Id, leftovers.Id } }
        );

        await Assert
            .That(
                answer
                    .Structured.GetProperty("wouldRemove")
                    .EnumerateArray()
                    .Select(m => m.GetProperty("title").GetString()!)
            )
            .IsEquivalentTo(["Frozen pizza", "Leftovers"]);
    }

    [Test]
    public async Task Each_refused_meal_is_named_with_what_to_fix()
    {
        using var site = CreateSite(out var token);
        var checkedMeal = new CheckedMeal(
            0,
            new PlanCheckMeal(Monday, Guid.NewGuid(), [Robin]),
            "Satay",
            [
                new PlanFault(
                    new NightFault(NightFaultKind.Allergy, Robin.Id, "Robin", "Peanut"),
                    true
                ),
            ]
        );
        (IError Refusal, string Expected)[] refusals =
        [
            (new NoSuchPlannedMeal(), "the week has no meal with that id"),
            (new PlannedMealNamedTwice(), "named twice"),
            (new PlannedMealAlsoRemoved(), "leave it out of changes"),
            (new PlannedMealChangeEmpty(), "names nothing to change"),
            (new PlannedMealNotRecipeMeal(), "only a recipe meal has a scale"),
            (
                new PlannedPlaceInvalid(true),
                "add it there with commit_week_plan and remove it here"
            ),
            (new PlannedMealScaleInvalid(1_000_000), "exact fraction or decimal above 0"),
            (new PlannedMealNoteTooLong(200), "longer than 200 characters"),
            (new PlannedMealEatersInvalid(PlannedMealEatersProblem.Empty), "name every eater"),
            (new PlanDayFull(12), "(12)"),
            (new LeftoversBeforeSource(true), "after leftovers of it"),
            (new LeftoversBeforeSource(false), "leftovers must come after the meal they are of"),
            (new PickHasAllergyConflict(checkedMeal), "Robin is allergic to Peanut"),
        ];
        var ids = refusals.Select(_ => Guid.NewGuid()).ToList();
        site.Answer<UpdateWeekPlan>(
            Result.Fail<WeekPlanUpdate>(
                new PlannedMealChangesRefused([
                    .. refusals.Select((r, i) => new PlannedMealChangeRefusal(ids[i], r.Refusal)),
                ])
            )
        );

        var answer = await site.CallAsync(
            token,
            Tool,
            new { date = FormatDay(0), removeMealIds = new[] { ids[0] } }
        );

        await Assert.That(answer.IsToolError).IsFalse().Because(answer.Body);
        await Assert.That(answer.Text).StartsWith("Nothing was changed: a call is all or nothing.");
        var output = answer.Structured;
        await Assert.That(output.GetProperty("changed").GetBoolean()).IsFalse();
        await Assert
            .That(output.GetProperty("week").ValueKind)
            .IsEqualTo(System.Text.Json.JsonValueKind.Null);
        var refused = output.GetProperty("refused").EnumerateArray().ToList();
        await Assert.That(refused.Count).IsEqualTo(refusals.Length);
        for (var i = 0; i < refusals.Length; i++)
        {
            await Assert.That(refused[i].GetProperty("mealId").GetString()).IsEqualTo($"{ids[i]}");
            await Assert
                .That(refused[i].GetProperty("reason").GetString())
                .Contains(refusals[i].Expected);
        }
    }

    [Test]
    public async Task Values_that_cannot_be_read_are_refused_by_meal_and_send_nothing()
    {
        using var site = CreateSite(out var token);
        var meal = Guid.NewGuid().ToString();
        var other = Guid.NewGuid().ToString();

        var answer = await site.CallAsync(
            token,
            Tool,
            new
            {
                date = FormatDay(0),
                changes = new object[]
                {
                    new { mealId = "Tuesday's dal", scale = "2" },
                    new { mealId = meal, day = "Thursday" },
                    new { mealId = other, eaterIds = new[] { "Robin" } },
                },
                removeMealIds = new[] { "the soup" },
            }
        );

        var refused = answer
            .Structured.GetProperty("refused")
            .EnumerateArray()
            .Select(r =>
                (
                    r.GetProperty("mealId").GetString()!,
                    r.GetProperty("reason").GetString()!.Split(' ')[0]
                )
            )
            .ToList();
        await Assert
            .That(refused)
            .IsEquivalentTo([
                ("Tuesday's dal", "mealId"),
                (meal, "day"),
                (other, "an"),
                ("the soup", "mealId"),
            ]);
        await Assert.That(site.FindSent<UpdateWeekPlan>()).IsEmpty();
    }

    [Test]
    public async Task An_empty_entry_is_refused_without_an_id_and_sends_nothing()
    {
        using var site = CreateSite(out var token);

        var answer = await site.CallAsync(
            token,
            Tool,
            new { date = FormatDay(0), changes = new object?[] { null } }
        );

        await Assert.That(answer.IsToolError).IsFalse().Because(answer.Body);
        var refused = answer.Structured.GetProperty("refused")[0];
        await Assert
            .That(refused.GetProperty("reason").GetString())
            .IsEqualTo("the entry is empty; give a mealId and what to change.");
        await Assert
            .That(
                !refused.TryGetProperty("mealId", out var mealId)
                    || mealId.ValueKind == System.Text.Json.JsonValueKind.Null
            )
            .IsTrue();
        await Assert.That(answer.Text).Contains("\n  the entry is empty;");
        await Assert.That(site.FindSent<UpdateWeekPlan>()).IsEmpty();
    }

    [Test]
    public async Task A_bad_date_a_week_out_of_range_or_a_wrong_number_of_meals_is_a_tool_error()
    {
        using (var site = CreateSite(out var token))
        {
            var answer = await site.CallAsync(token, Tool, new { date = "soon" });

            await Assert.That(answer.IsToolError).IsTrue();
            await Assert.That(answer.Text).Contains("yyyy-MM-dd");
            await Assert.That(site.FindSent<UpdateWeekPlan>()).IsEmpty();
        }
        (IError Refusal, string Expected)[] refusals =
        [
            (new WeekInvalid(WeekProblem.OutOfRange), "1900 to 2999"),
            (new PlannedMealCountInvalid(21), "1 to 21 meals"),
        ];
        foreach (var (refusal, expected) in refusals)
        {
            using var site = CreateSite(out var token);
            site.Answer<UpdateWeekPlan>(Result.Fail<WeekPlanUpdate>(refusal));

            var answer = await site.CallAsync(token, Tool, new { date = FormatDay(0) });

            await Assert.That(answer.IsToolError).IsTrue();
            await Assert.That(answer.Text).Contains(expected);
        }
    }

    [Test]
    [Arguments(AccessTokenPermissions.ChangeWeekPlan)]
    [Arguments(AccessTokenPermissions.ReadOnly)]
    public async Task A_token_without_the_permission_is_not_shown_it_and_is_refused(
        AccessTokenPermissions permissions
    )
    {
        using var site = new McpSite();
        var token = site.IssueToken(permissions);

        var listed = await site.ListToolsAsync(token);
        var answer = await site.CallAsync(token, Tool, new { date = FormatDay(0) });

        await Assert
            .That(
                listed
                    .Result.GetProperty("tools")
                    .EnumerateArray()
                    .Select(t => t.GetProperty("name").GetString()!)
            )
            .DoesNotContain(Tool);
        var error = answer.Message!.Value.GetProperty("error");
        await Assert.That(error.GetProperty("message").GetString()).Contains("forbidden");
        await Assert.That(site.FindSent<UpdateWeekPlan>()).IsEmpty();
    }
}
