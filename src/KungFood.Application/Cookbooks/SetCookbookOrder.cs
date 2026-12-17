using KungFood.Domain.Cookbooks;
using KungFood.Domain.Households;

namespace KungFood.Application.Cookbooks;

/// <summary>
/// Sets the order of a cookbook: the recipes in no section, then each section with its recipes.
/// It must hold exactly the recipes and sections the cookbook has now, each once.
/// </summary>
public sealed record SetCookbookOrder(
    Caller Caller,
    Guid CookbookId,
    IReadOnlyList<Guid> RecipeIds,
    IReadOnlyList<CookbookSectionOrder> Sections
) : IHouseholdScoped
{
    /// <summary>The order of a cookbook that has no sections.</summary>
    public SetCookbookOrder(Caller caller, Guid cookbookId, IReadOnlyList<Guid> recipeIds)
        : this(caller, cookbookId, recipeIds, []) { }
}
