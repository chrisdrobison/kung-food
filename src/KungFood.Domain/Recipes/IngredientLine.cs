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
);
