namespace KungFood.Application.Recipes;

/// <summary>An ingredient line the parser could not read, so it was saved as its text only. <paramref name="GroupNumber"/> counts from 1.</summary>
public sealed record UnsureLine(int GroupNumber, string? GroupName, string Text);
