namespace KungFood.DataSources.Postgres.Recipes;

public sealed class Step
{
    public Guid HouseholdId { get; set; }

    public Guid Id { get; set; }

    public Guid GroupId { get; set; }

    public int Position { get; set; }

    public string Text { get; set; } = "";

    public List<StepIngredientLink> Links { get; set; } = [];
}
