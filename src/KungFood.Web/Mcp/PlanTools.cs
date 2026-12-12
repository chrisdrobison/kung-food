using System.ComponentModel;
using FluentResults;
using KungFood.Application.Planning;
using KungFood.Domain.Planning;
using KungFood.Web.Auth;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using Wolverine;

namespace KungFood.Web.Mcp;

[McpServerToolType]
internal sealed class PlanTools(IMessageBus bus, IHttpContextAccessor http, TimeProvider clock)
{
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
            new GetWeekPlan(http.HttpContext!.Caller(), WeekPlanRules.MondayOf(day)),
            cancellationToken
        );
        return read.IsFailed
            ? McpReply.Error("That date is outside the weeks the plan can hold (1900 to 2999).")
            : WeekPlanReply.From(read.Value);
    }
}
