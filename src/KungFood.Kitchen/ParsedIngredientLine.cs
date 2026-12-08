namespace KungFood.Kitchen;

/// <param name="Original">The text exactly as given.</param>
/// <param name="Quantity">The amount and unit, or null when the line has none or could not be read.</param>
/// <param name="Food">The food text, or null when the line could not be read.</param>
/// <param name="Note">What follows the food, such as a preparation, or null.</param>
public sealed record ParsedIngredientLine(
    string Original,
    Quantity? Quantity,
    string? Food,
    string? Note
)
{
    public bool IsParsed => Food is not null;
}
