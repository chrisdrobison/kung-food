using KungFood.Domain.Foods;
using KungFood.Kitchen;

namespace KungFood.Domain.Recipes;

/// <summary>
/// One ingredient. <paramref name="Text"/> is the original text and is always kept; the other parts are optional
/// structure. <paramref name="Quantity"/> is an exact amount or an exact range and carries the unit.
/// </summary>
public sealed record IngredientLine(
    Guid Id,
    string Text,
    Quantity? Quantity,
    string? Food,
    string? Note
)
{
    /// <summary>The catalogue food this line is about. Never stored: read handlers work it out (<see cref="RecipeFoods"/>), so a saved recipe has none.</summary>
    public Food? KnownFood { get; init; }
}
