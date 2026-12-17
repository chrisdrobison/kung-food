using KungFood.Domain.Households;

namespace KungFood.Application.Cookbooks;

/// <summary>Renames a section of a cookbook of the caller's household. Its recipes and place stay.</summary>
public sealed record RenameCookbookSection(
    Caller Caller,
    Guid CookbookId,
    Guid SectionId,
    string Name
) : IHouseholdScoped;
