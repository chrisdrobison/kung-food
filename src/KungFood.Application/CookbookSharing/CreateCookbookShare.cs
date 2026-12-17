using KungFood.Domain.CookbookSharing;
using KungFood.Domain.Households;

namespace KungFood.Application.CookbookSharing;

/// <summary>A member makes a link that gives another household a cookbook of the caller's household to read or to edit. The answer carries the token, once.</summary>
public sealed record CreateCookbookShare(
    Caller Caller,
    Guid CookbookId,
    CookbookShareRole Role = CookbookShareRole.Viewer
) : IHouseholdScoped;
