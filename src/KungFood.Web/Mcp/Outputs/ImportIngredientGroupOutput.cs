namespace KungFood.Web.Mcp.Outputs;

/// <param name="Name">The group's name; null for lines under no heading.</param>
/// <param name="Lines">Each line's text as the draft holds it.</param>
internal sealed record ImportIngredientGroupOutput(string? Name, IReadOnlyList<string> Lines);
