namespace KungFood.DataSources.Postgres.Recipes;

public sealed class IngredientGroup
{
    public Guid HouseholdId { get; set; }

    public Guid Id { get; set; }

    public Guid RecipeId { get; set; }

    public int Position { get; set; }

    public string? Name { get; set; }

    public List<IngredientLine> Lines { get; set; } = [];
}
