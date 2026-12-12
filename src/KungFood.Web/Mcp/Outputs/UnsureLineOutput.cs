namespace KungFood.Web.Mcp.Outputs;

/// <param name="Group">The ingredient group's name; null for lines under no heading.</param>
/// <param name="GroupNumber">The group's place among the recipe's ingredient groups, from 1.</param>
/// <param name="Text">The line as saved, which the parser could not read into an amount, unit and food.</param>
internal sealed record UnsureLineOutput(string? Group, int GroupNumber, string Text);
