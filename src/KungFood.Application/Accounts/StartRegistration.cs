using KungFood.Domain.Households;

namespace KungFood.Application.Accounts;

/// <summary>Checks a would-be account and names the one to create. Email and display name arrive as typed.</summary>
[OutsideHousehold("An account belongs to a person, not to a household.")]
public sealed record StartRegistration(string Email, string DisplayName);
