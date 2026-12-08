namespace KungFood.DataSources.Postgres.Recipes;

public sealed class Recipe
{
    public Guid HouseholdId { get; set; }

    public Guid Id { get; set; }

    public string Title { get; set; } = "";

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public int Version { get; set; }

    public List<IngredientGroup> IngredientGroups { get; set; } = [];

    public List<StepGroup> StepGroups { get; set; } = [];
}
