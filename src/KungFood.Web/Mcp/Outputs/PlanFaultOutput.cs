namespace KungFood.Web.Mcp.Outputs;

/// <param name="Kind"><c>allergy</c>, <c>avoided</c>, <c>over-time</c> or <c>refused-twice</c>.</param>
/// <param name="Blocking">True for an allergy, which commit_week_plan refuses; false for a warning.</param>
/// <param name="EaterId">The eater it is about, for every kind but over-time.</param>
/// <param name="Food">The food, for an allergy or an avoided food.</param>
/// <param name="Minutes">The recipe's total time, for over-time.</param>
/// <param name="LimitMinutes">The day's limit, for over-time.</param>
/// <param name="Message">The same fault in a sentence.</param>
internal sealed record PlanFaultOutput(
    string Kind,
    bool Blocking,
    Guid? EaterId,
    string? Eater,
    string? Food,
    int? Minutes,
    int? LimitMinutes,
    string Message
);
