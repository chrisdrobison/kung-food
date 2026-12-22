using System.ComponentModel;
using FluentResults;
using KungFood.Application.CookLog;
using KungFood.Application.Recipes;
using KungFood.Domain.CookLog;
using KungFood.Web.Auth;
using KungFood.Web.Mcp.Inputs;
using Microsoft.AspNetCore.Authorization;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Wolverine;

namespace KungFood.Web.Mcp;

[McpServerToolType]
internal sealed class CookLogTools(IMessageBus bus, IHttpContextAccessor http, TimeProvider clock)
{
    [McpServerTool(
        Name = "log_cook",
        Title = "Log that a recipe was cooked",
        ReadOnly = false,
        Destructive = false,
        Idempotent = false,
        OpenWorld = false,
        OutputSchemaType = typeof(Outputs.CookLoggedOutput),
        UseStructuredContent = true
    )]
    [Authorize(Policy = McpAccessPolicy.ChangeCookLog)]
    [Description(
        "Records that the household cooked one recipe, as the app's I cooked this does: a new entry in the recipe's cook log with the date, the exact scale, an optional note "
            + "and, for any eater who has one, a verdict (Loved, Liked, Tolerated or Refused). Each call adds one entry, so a call repeated adds a second; "
            + "it never changes or deletes an entry. The date is the person's own calendar date, yyyy-MM-dd, not before 1900 and not more than a day after the server's UTC date; leave it out for the server's UTC date. "
            + "The scale is exact, such as 1/2, 3/2 or 1.5; leave it out for 1. Eater ids for verdicts are the eaterRefs get_week_plan gives; an eater may have one verdict. "
            + "Verdicts shape what the meal planner proposes next, so give one only when the person said it. Log only what the person has told you was cooked."
    )]
    public async Task<CallToolResult> LogCook(
        [Description("The recipe's id, as search_recipes gives it.")] string recipeId,
        [Description("The day it was cooked, yyyy-MM-dd. Leave out for the server's UTC date.")]
            string? date = null,
        [Description(
            "How much was cooked, an exact fraction or decimal such as 3/2. Leave out for 1."
        )]
            string? scale = null,
        [Description("A note on the cook, at most 1000 characters.")] string? note = null,
        [Description("A verdict for each eater who has one, at most one per eater.")]
            IReadOnlyList<CookVerdictEntry>? verdicts = null,
        CancellationToken cancellationToken = default
    )
    {
        if (!Guid.TryParse(recipeId, out var recipe))
            return McpReply.Error(
                "recipeId must be a recipe id such as the ones search_recipes gives. Nothing was logged."
            );

        var cookedOn = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        if (
            !string.IsNullOrWhiteSpace(date)
            && !DateOnly.TryParseExact(date.Trim(), "yyyy-MM-dd", out cookedOn)
        )
            return McpReply.Error(
                "date must be a calendar date written yyyy-MM-dd, such as 2026-12-14. Nothing was logged."
            );

        var exact = CookLogRules.ParseScale(string.IsNullOrWhiteSpace(scale) ? null : scale);
        if (exact is not { } factor)
            return McpReply.Error(
                "scale must be an exact fraction or decimal above 0, such as 1/2, 2 or 1.5, with no part over 1,000,000. Nothing was logged."
            );

        List<CookLogVerdictInput> drafts = [];
        foreach (var (verdict, index) in (verdicts ?? []).Select((v, i) => (v, i)))
        {
            if (!Guid.TryParse(verdict.EaterId, out var eater))
                return McpReply.Error(
                    $"verdicts[{index}].eaterId is not an id; use the eaterRefs get_week_plan gives. Nothing was logged."
                );
            if (
                !Enum.TryParse<Verdict>(verdict.Verdict?.Trim(), ignoreCase: true, out var kind)
                || !Enum.IsDefined(kind)
            )
                return McpReply.Error(
                    $"verdicts[{index}].verdict must be Loved, Liked, Tolerated or Refused. Nothing was logged."
                );
            drafts.Add(new CookLogVerdictInput(eater, kind, verdict.Note));
        }

        var recorded = await bus.InvokeAsync<Result<CookLogEntry>>(
            new RecordCookLogEntry(
                http.HttpContext!.GetCaller(),
                recipe,
                new CookLogEntryInput(
                    cookedOn,
                    (long)factor.Numerator,
                    (long)factor.Denominator,
                    note,
                    drafts
                )
            ),
            cancellationToken
        );
        return recorded.IsSuccess
            ? CookLoggedReply.From(recorded.Value)
            : McpReply.Error(DescribeRefusal(recorded.Errors[0]));
    }

    private static string DescribeRefusal(IError error) =>
        error switch
        {
            NoSuchRecipe =>
                "There is no recipe with that id in this household. Use search_recipes to find one. Nothing was logged.",
            CookLogDateInvalid { Problem: CookLogDateProblem.Future } =>
                "date is more than a day after the server's date. Nothing was logged.",
            CookLogDateInvalid { Problem: CookLogDateProblem.TooOld } =>
                "date is before 1900. Nothing was logged.",
            CookLogDateInvalid => "date is not valid. Nothing was logged.",
            CookLogNoteTooLong { EaterId: { } eater } limit =>
                $"The note in the verdict for eater {eater} is longer than {limit.Limit} characters. Nothing was logged.",
            CookLogNoteTooLong limit =>
                $"note is longer than {limit.Limit} characters. Nothing was logged.",
            CookLogVerdictInvalid
            {
                Problem: CookLogVerdictProblem.UnknownEater,
                EaterId: { } eater
            } =>
                $"eater {eater} is not in this household; use the eaterRefs get_week_plan gives. Nothing was logged.",
            CookLogVerdictInvalid
            {
                Problem: CookLogVerdictProblem.RepeatedEater,
                EaterId: { } eater
            } =>
                $"eater {eater} has more than one verdict; give each eater one. Nothing was logged.",
            _ => error.Message,
        };
}
