namespace KungFood.Web.Mcp.Outputs;

/// <param name="Id">The eater's id, which commit_week_plan takes in eaterIds.</param>
internal sealed record EaterRefOutput(Guid Id, string Name);
