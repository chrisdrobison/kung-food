using KungFood.Domain.CookbookSharing;
using KungFood.Domain.Households;

namespace KungFood.Application.CookbookSharing;

/// <summary>A member of the household that has the cookbook changes what a household that reads it may do. It counts from that household's next request.</summary>
public sealed record SetCookbookShareRole(
    Caller Caller,
    Guid CookbookId,
    Guid ShareId,
    CookbookShareRole Role
) : IHouseholdScoped;
