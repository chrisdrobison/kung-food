using KungFood.Domain.Households;

namespace KungFood.Application.CookbookSharing;

/// <summary>A member lists the households that read a cookbook of the household, and its links not yet used.</summary>
public sealed record ListCookbookShares(Caller Caller, Guid CookbookId) : IHouseholdScoped;
