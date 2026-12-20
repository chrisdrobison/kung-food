namespace KungFood.Contracts;

/// <summary>The settings of the whole server that an admin can change.</summary>
/// <param name="ModelBudgetUsd">What each household may spend on models a month, in US dollars, unless it has its own budget. From 0 to 10000, in whole cents.</param>
public sealed record AdminSettings(decimal ModelBudgetUsd);
