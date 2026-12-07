using KungFood.Domain.Households;

namespace KungFood.Application.Households;

/// <summary>Lists the households an account is a member of.</summary>
[OutsideHousehold("Answers which households an account has, so it cannot start inside one.")]
public sealed record ListHouseholds(Guid AccountId);
