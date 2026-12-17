using KungFood.Domain.Households;

namespace KungFood.Application.CookbookSharing;

/// <summary>An editing household sets the order of a shared cookbook's recipes. <paramref name="RecipeIds"/> must hold exactly the recipes it has now, each once.</summary>
public sealed record SetSharedCookbookOrder(
    Caller Caller,
    Guid CookbookId,
    IReadOnlyList<Guid> RecipeIds
) : IHouseholdScoped;
