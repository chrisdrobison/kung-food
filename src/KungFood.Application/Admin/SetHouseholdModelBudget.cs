namespace KungFood.Application.Admin;

/// <summary>Sets or clears one household's monthly model budget and records the change.</summary>
/// <param name="HouseholdId">The household.</param>
/// <param name="Usd">The amount in US dollars; null returns the household to the server's default.</param>
public sealed record SetHouseholdModelBudget(Guid AdminId, Guid HouseholdId, decimal? Usd);
