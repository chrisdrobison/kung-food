namespace KungFood.Application.Admin;

/// <summary>Gives one household its own monthly model budget, or takes it away, and records it. Answers <c>Result</c>; an amount that is not from $0 to $10,000 in whole cents is <see cref="BudgetInvalid"/>, an unknown household is <c>NoSuchHousehold</c>. Saving what is already there changes and records nothing. The caller has already passed the instance admin policy.</summary>
/// <param name="AdminId">The admin changing it.</param>
/// <param name="HouseholdId">The household.</param>
/// <param name="Usd">The amount in US dollars; null returns the household to the server's default.</param>
public sealed record SetHouseholdModelBudget(Guid AdminId, Guid HouseholdId, decimal? Usd);
