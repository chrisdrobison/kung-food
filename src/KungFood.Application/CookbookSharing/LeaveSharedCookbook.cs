using KungFood.Domain.Households;

namespace KungFood.Application.CookbookSharing;

/// <summary>The caller's household stops reading a cookbook another household shares. The cookbook is not changed.</summary>
public sealed record LeaveSharedCookbook(Caller Caller, Guid CookbookId) : IHouseholdScoped;
