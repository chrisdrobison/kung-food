using KungFood.Domain.Imports;

namespace KungFood.DataSources.Postgres.Recipes;

public sealed class Recipe
{
    public Guid HouseholdId { get; set; }

    public Guid Id { get; set; }

    public string Title { get; set; } = "";

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public int Version { get; set; }

    public string? ProvenanceSourceUrl { get; set; }

    public ExtractedMethod? ProvenanceMethod { get; set; }

    public Guid? ProvenanceImportId { get; set; }

    public DateTimeOffset? ProvenanceImportedAt { get; set; }

    public int? ProvenanceParserVersion { get; set; }

    public string? ProvenanceAiModel { get; set; }

    public string? ProvenanceFileName { get; set; }

    public List<IngredientGroup> IngredientGroups { get; set; } = [];

    public List<StepGroup> StepGroups { get; set; } = [];
}
