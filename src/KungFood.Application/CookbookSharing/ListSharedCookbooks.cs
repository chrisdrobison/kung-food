using KungFood.Domain.Households;

namespace KungFood.Application.CookbookSharing;

/// <summary>Lists the cookbooks of other households that the caller's household reads.</summary>
public sealed record ListSharedCookbooks(Caller Caller) : IHouseholdScoped;
