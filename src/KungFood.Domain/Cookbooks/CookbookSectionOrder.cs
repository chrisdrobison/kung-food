namespace KungFood.Domain.Cookbooks;

/// <summary>A section as an order proposes it: which recipes it is to hold, in order.</summary>
public sealed record CookbookSectionOrder(Guid Id, IReadOnlyList<Guid> RecipeIds);
