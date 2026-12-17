using KungFood.Domain.Cookbooks;
using KungFood.Domain.Households;

namespace KungFood.Application.Cookbooks;

/// <summary>
/// Puts recipes in no section into sections of a cookbook of the caller's household, making the new ones at the end, all or nothing.
/// Answers the cookbook's sections as they are after the change.
/// </summary>
public sealed record AddSuggestedCookbookSections(
    Caller Caller,
    Guid CookbookId,
    IReadOnlyList<SuggestedSection> Sections
) : IHouseholdScoped;
