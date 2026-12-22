using KungFood.Domain.Cookbooks;
using KungFood.Domain.Households;

namespace KungFood.Application.Recipes;

/// <summary>
/// Puts tags on recipes of a cookbook of the caller's household, each recipe that gains one saved as its next version, one at a time.
/// A recipe that has a tag already is skipped. Everything is checked before the first save. Answers how many recipes changed.
/// </summary>
public sealed record AddSuggestedCookbookTags(
    Caller Caller,
    Guid CookbookId,
    IReadOnlyList<AcceptedTag> Tags
) : IHouseholdScoped;
