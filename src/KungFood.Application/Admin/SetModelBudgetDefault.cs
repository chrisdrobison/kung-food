namespace KungFood.Application.Admin;

/// <summary>Saves the server's default monthly model budget, and records it. Answers <c>Result</c>; an amount that is not from $0 to $10,000 in whole cents is <see cref="BudgetInvalid"/>. Saving what is already saved changes and records nothing. The caller has already passed the instance admin policy.</summary>
/// <param name="AdminId">The admin changing it.</param>
/// <param name="Usd">The amount, in US dollars.</param>
public sealed record SetModelBudgetDefault(Guid AdminId, decimal Usd);
