namespace KungFood.Contracts;

/// <summary>A household's own monthly model budget.</summary>
/// <param name="Usd">From 0 to 10000, in whole cents. 0 turns built-in AI off for the household.</param>
public sealed record AdminHouseholdBudget(decimal Usd);
