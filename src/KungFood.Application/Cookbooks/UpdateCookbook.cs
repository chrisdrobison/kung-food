using KungFood.Domain.Households;

namespace KungFood.Application.Cookbooks;

/// <summary>Renames a cookbook of the caller's household and replaces its description. Its recipes stay as they are.</summary>
public sealed record UpdateCookbook(
    Caller Caller,
    Guid CookbookId,
    string Name,
    string? Description
) : IHouseholdScoped;
