namespace KungFood.Web.Mcp.Outputs;

/// <param name="Name">The group's name; null for steps under no heading.</param>
/// <param name="Steps">Each step's text.</param>
internal sealed record ImportStepGroupOutput(string? Name, IReadOnlyList<string> Steps);
