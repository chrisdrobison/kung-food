namespace KungFood.Contracts;

/// <summary>A cookbook to start in the household. It starts with no recipes.</summary>
/// <param name="Name">What the household calls it: 1 to 80 characters once trimmed and with runs of whitespace made one space. Two cookbooks of a household cannot have names that differ only in case or accents.</param>
/// <param name="Description">What it is for, up to 500 characters. Omitted or blank means none.</param>
public sealed record NewCookbook(string? Name, string? Description);
