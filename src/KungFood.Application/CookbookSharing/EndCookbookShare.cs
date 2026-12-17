using KungFood.Domain.Households;

namespace KungFood.Application.CookbookSharing;

/// <summary>A member stops a household reading a cookbook, or withdraws a link not yet used.</summary>
public sealed record EndCookbookShare(Caller Caller, Guid CookbookId, Guid ShareId)
    : IHouseholdScoped;
