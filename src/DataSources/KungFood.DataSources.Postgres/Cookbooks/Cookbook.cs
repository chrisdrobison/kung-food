using KungFood.Domain.Cookbooks;

namespace KungFood.DataSources.Postgres.Cookbooks;

public sealed class Cookbook
{
    public Guid HouseholdId { get; set; }

    public Guid Id { get; set; }

    public string Name { get; set; } = "";

    public string NameKey { get; set; } = "";

    public string? Description { get; set; }

    public CookbookColour Colour { get; set; }

    /// <summary>The recipe chosen for the picture. Not a foreign key: it is kept when the recipe is taken out of the cookbook.</summary>
    public Guid? CoverRecipeId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
