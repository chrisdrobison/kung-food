using KungFood.Domain.Cookbooks;
using KungFood.Domain.Households;

namespace KungFood.Application.CookbookSharing;

/// <summary>
/// An editing household sets the order of a shared cookbook: the recipes in no section, then each section with its recipes.
/// It must hold exactly the recipes and sections the cookbook has now, each once.
/// </summary>
public sealed record SetSharedCookbookOrder(
    Caller Caller,
    Guid CookbookId,
    IReadOnlyList<Guid> RecipeIds,
    IReadOnlyList<CookbookSectionOrder> Sections
) : IHouseholdScoped
{
    /// <summary>The order of a cookbook that has no sections.</summary>
    public SetSharedCookbookOrder(Caller caller, Guid cookbookId, IReadOnlyList<Guid> recipeIds)
        : this(caller, cookbookId, recipeIds, []) { }
}
