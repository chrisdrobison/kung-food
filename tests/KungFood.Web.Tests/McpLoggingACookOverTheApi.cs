using FluentResults;
using KungFood.Application.CookLog;
using KungFood.Application.Recipes;
using KungFood.Domain.AccessTokens;
using KungFood.Domain.CookLog;
using KungFood.Kitchen;

namespace KungFood.Web.Tests;

/// <summary>
/// The tool that logs a cook, with nothing behind it: each answer the cook log handler can give is stubbed at the bus (EdgeOnlySite). The
/// cook log's own rules are tested once, in the cook log's use-case tests; which tokens are offered the tool is in
/// McpSavingARecipeOverTheApi.
/// </summary>
public class McpLoggingACookOverTheApi
{
    private static readonly Guid Recipe = Guid.NewGuid();
    private static readonly Guid Sam = Guid.NewGuid();

    private static CookLogEntry CreateEntry(
        DateOnly? on = null,
        Rational? scale = null,
        string? note = null,
        params EaterVerdict[] verdicts
    ) =>
        new(
            Guid.NewGuid(),
            Recipe,
            on ?? new DateOnly(2026, 12, 14),
            scale ?? Rational.One,
            note,
            Guid.NewGuid(),
            DateTimeOffset.UtcNow,
            verdicts
        );

    [Test]
    public async Task A_cook_is_sent_as_the_cook_log_command_for_the_caller_with_the_date_scale_note_and_verdicts_and_answered_with_the_entry()
    {
        using var site = new McpSite();
        var token = site.IssueToken(AccessTokenPermissions.ChangeCookLog);
        var entry = CreateEntry(
            new DateOnly(2026, 12, 13),
            new Rational(3, 2),
            "Added chili flakes",
            new EaterVerdict(Sam, "Sam", Verdict.Loved, "Seconds")
        );
        site.Answer<RecordCookLogEntry>(Result.Ok(entry));

        var logged = await site.CallAsync(
            token,
            "log_cook",
            new
            {
                recipeId = Recipe,
                date = "2026-12-13",
                scale = "3/2",
                note = "Added chili flakes",
                verdicts = new[]
                {
                    new
                    {
                        eaterId = Sam,
                        verdict = "loved",
                        note = "Seconds",
                    },
                },
            }
        );

        var sent = site.FindSent<RecordCookLogEntry>().Single();
        await Assert.That(sent.Caller.HouseholdId).IsEqualTo(site.Household);
        await Assert.That(sent.Caller.AccountId).IsEqualTo(site.Account);
        await Assert.That(sent.RecipeId).IsEqualTo(Recipe);
        await Assert.That(sent.PlannedMeal).IsNull();
        await Assert.That(sent.Entry.CookedOn).IsEqualTo(new DateOnly(2026, 12, 13));
        await Assert.That(sent.Entry.ScaleNumerator).IsEqualTo(3);
        await Assert.That(sent.Entry.ScaleDenominator).IsEqualTo(2);
        await Assert.That(sent.Entry.Note).IsEqualTo("Added chili flakes");
        await Assert
            .That(sent.Entry.Verdicts.Single())
            .IsEqualTo(new CookLogVerdictInput(Sam, Verdict.Loved, "Seconds"));
        await Assert.That(logged.IsToolError).IsFalse().Because(logged.Body);
        await Assert.That(logged.Structured.GetProperty("id").GetGuid()).IsEqualTo(entry.Id);
        await Assert.That(logged.Structured.GetProperty("recipeId").GetGuid()).IsEqualTo(Recipe);
        await Assert
            .That(logged.Structured.GetProperty("cookedOn").GetString())
            .IsEqualTo("2026-12-13");
        await Assert.That(logged.Structured.GetProperty("scale").GetString()).IsEqualTo("3/2");
        var verdict = logged.Structured.GetProperty("verdicts").EnumerateArray().Single();
        await Assert.That(verdict.GetProperty("eater").GetString()).IsEqualTo("Sam");
        await Assert.That(verdict.GetProperty("verdict").GetString()).IsEqualTo("Loved");
        await Assert.That(logged.Text).Contains("cooked on 2026-12-13").And.Contains("Sam: loved");
    }

    [Test]
    public async Task Left_out_the_date_is_the_servers_utc_today_the_scale_is_one_and_there_are_no_verdicts()
    {
        using var site = new McpSite();
        var token = site.IssueToken(AccessTokenPermissions.ChangeCookLog);
        site.Answer<RecordCookLogEntry>(Result.Ok(CreateEntry()));
        var before = DateOnly.FromDateTime(DateTime.UtcNow);

        await site.CallAsync(token, "log_cook", new { recipeId = Recipe });

        var after = DateOnly.FromDateTime(DateTime.UtcNow);
        var sent = site.FindSent<RecordCookLogEntry>().Single().Entry;
        await Assert.That(sent.CookedOn!.Value).IsGreaterThanOrEqualTo(before);
        await Assert.That(sent.CookedOn!.Value).IsLessThanOrEqualTo(after);
        await Assert.That(sent.ScaleNumerator).IsEqualTo(1);
        await Assert.That(sent.ScaleDenominator).IsEqualTo(1);
        await Assert.That(sent.Note).IsNull();
        await Assert.That(sent.Verdicts).IsEmpty();
    }

    [Test]
    public async Task Each_refusal_the_cook_log_gives_is_a_tool_error_that_names_the_field_or_eater_and_says_nothing_was_logged()
    {
        var stranger = Guid.NewGuid();
        (IError Refusal, string[] Expected)[] refusals =
        [
            (new NoSuchRecipe(), ["no recipe with that id"]),
            (new CookLogDateInvalid(CookLogDateProblem.Future), ["date is more than a day after"]),
            (new CookLogDateInvalid(CookLogDateProblem.TooOld), ["date is before 1900"]),
            (new CookLogNoteTooLong(1000), ["note is longer than 1000"]),
            (new CookLogNoteTooLong(200, Sam), [$"verdict for eater {Sam}", "200"]),
            (
                new CookLogVerdictInvalid(CookLogVerdictProblem.UnknownEater, stranger),
                [$"eater {stranger} is not in this household"]
            ),
            (
                new CookLogVerdictInvalid(CookLogVerdictProblem.RepeatedEater, Sam),
                [$"eater {Sam} has more than one verdict"]
            ),
        ];

        foreach (var (refusal, expected) in refusals)
        {
            using var site = new McpSite();
            var token = site.IssueToken(AccessTokenPermissions.ChangeCookLog);
            site.Answer<RecordCookLogEntry>(Result.Fail<CookLogEntry>(refusal));

            var answer = await site.CallAsync(token, "log_cook", new { recipeId = Recipe });

            await Assert.That(answer.IsToolError).IsTrue();
            await Assert.That(answer.Text).Contains("Nothing was logged");
            foreach (var part in expected)
                await Assert.That(answer.Text).Contains(part);
        }
    }

    [Test]
    [Arguments("chili", null, null, null, "recipeId must be a recipe id")]
    [Arguments(null, "13 Dec", null, null, "date must be a calendar date written yyyy-MM-dd")]
    [Arguments(null, null, "0", null, "scale must be an exact fraction or decimal above 0")]
    [Arguments(null, null, "lots", null, "scale must be an exact fraction or decimal above 0")]
    [Arguments(null, null, null, "sam", "verdicts[0].eaterId is not an id")]
    [Arguments(null, null, null, "great", "verdicts[0].verdict must be Loved, Liked")]
    public async Task Input_that_cannot_be_read_is_a_tool_error_naming_the_field_and_sends_nothing(
        string? recipeId,
        string? date,
        string? scale,
        string? bad,
        string expected
    )
    {
        using var site = new McpSite();
        var token = site.IssueToken(AccessTokenPermissions.ChangeCookLog);
        var verdicts = bad switch
        {
            null => null,
            "sam" => new[] { new { eaterId = "sam", verdict = "Loved" } },
            _ => [new { eaterId = Sam.ToString(), verdict = bad }],
        };

        var answer = await site.CallAsync(
            token,
            "log_cook",
            new
            {
                recipeId = recipeId ?? Recipe.ToString(),
                date,
                scale,
                verdicts,
            }
        );

        await Assert.That(answer.IsToolError).IsTrue();
        await Assert.That(answer.Text).Contains(expected).And.Contains("Nothing was logged");
        await Assert.That(site.FindSent<RecordCookLogEntry>()).IsEmpty();
    }

    [Test]
    public async Task The_tool_is_not_read_only_not_destructive_not_idempotent_closed_world_and_says_it_never_changes_an_entry()
    {
        using var site = new McpSite();
        var token = site.IssueToken(AccessTokenPermissions.ChangeCookLog);

        var listed = await site.ListToolsAsync(token);

        var tool = listed
            .Result.GetProperty("tools")
            .EnumerateArray()
            .Single(t => t.GetProperty("name").GetString() == "log_cook");
        var hints = tool.GetProperty("annotations");
        await Assert.That(hints.GetProperty("readOnlyHint").GetBoolean()).IsFalse();
        await Assert.That(hints.GetProperty("destructiveHint").GetBoolean()).IsFalse();
        await Assert.That(hints.GetProperty("idempotentHint").GetBoolean()).IsFalse();
        await Assert.That(hints.GetProperty("openWorldHint").GetBoolean()).IsFalse();
        await Assert.That(tool.TryGetProperty("outputSchema", out _)).IsTrue();
        await Assert
            .That(tool.GetProperty("description").GetString())
            .Contains("never changes or deletes an entry")
            .And.Contains("get_week_plan");
        var input = tool.GetProperty("inputSchema").ToString();
        foreach (
            var field in new[]
            {
                "recipeId",
                "date",
                "scale",
                "note",
                "verdicts",
                "eaterId",
                "verdict",
            }
        )
            await Assert.That(input).Contains($"\"{field}\"").Because(field);
    }

    [Test]
    [Arguments(AccessTokenPermissions.ReadOnly)]
    [Arguments(
        AccessTokenPermissions.ChangeShoppingList
            | AccessTokenPermissions.ChangeWeekPlan
            | AccessTokenPermissions.ChangeRecipes
    )]
    public async Task A_token_without_the_permission_is_refused_and_nothing_is_sent(
        AccessTokenPermissions permissions
    )
    {
        using var site = new McpSite();
        var token = site.IssueToken(permissions);

        var answer = await site.CallAsync(token, "log_cook", new { recipeId = Recipe });

        var error = answer.Message!.Value.GetProperty("error");
        await Assert.That(error.GetProperty("code").GetInt32()).IsEqualTo(-32600);
        await Assert.That(error.GetProperty("message").GetString()).Contains("forbidden");
        await Assert.That(site.FindSent<RecordCookLogEntry>()).IsEmpty();
    }
}
