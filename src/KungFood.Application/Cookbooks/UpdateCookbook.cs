using KungFood.Domain.Cookbooks;
using KungFood.Domain.Households;

namespace KungFood.Application.Cookbooks;

/// <summary>Renames a cookbook of the caller's household and replaces its description, and its colour when one is given. Its recipes stay as they are.</summary>
public sealed record UpdateCookbook(
    Caller Caller,
    Guid CookbookId,
    string Name,
    string? Description,
    CookbookColour? Colour = null
) : IHouseholdScoped;
