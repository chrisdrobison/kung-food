namespace KungFood.Domain.Recipes;

/// <summary>A time was added (<paramref name="FromMinutes"/> null), removed (<paramref name="ToMinutes"/> null) or changed.</summary>
public sealed record TimeChanged(RecipeTime Time, int? FromMinutes, int? ToMinutes) : RecipeChange;
