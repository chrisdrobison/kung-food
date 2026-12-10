using KungFood.Domain.Households;

namespace KungFood.Application.Cookbooks;

/// <summary>Sets the order of a cookbook's recipes. <paramref name="RecipeIds"/> must hold exactly the recipes it has now, each once.</summary>
public sealed record SetCookbookOrder(Caller Caller, Guid CookbookId, IReadOnlyList<Guid> RecipeIds)
    : IHouseholdScoped;
