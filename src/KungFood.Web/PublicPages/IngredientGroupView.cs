using KungFood.Kitchen;

namespace KungFood.Web.PublicPages;

/// <summary>A group of ingredient lines, each cut after its amount; <paramref name="Name"/> is null for a recipe with no sections.</summary>
public sealed record IngredientGroupView(string? Name, IReadOnlyList<AmountSplit> Lines);
