using System.Numerics;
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

    public ExtractionSource? ProvenanceMethod { get; set; }

    public Guid? ProvenanceImportId { get; set; }

    public DateTimeOffset? ProvenanceImportedAt { get; set; }

    public int? ProvenanceParserVersion { get; set; }

    public string? ProvenanceAiModel { get; set; }

    public string? ProvenanceFileName { get; set; }

    public string? ProvenanceDriveFileId { get; set; }

    public string? ProvenanceAssistantTokenName { get; set; }

    public Guid? ProvenanceAssistantTokenId { get; set; }

    public string? CopiedFromHouseholdName { get; set; }

    public Guid? CopiedFromCookbookId { get; set; }

    public Guid? CopiedFromRecipeId { get; set; }

    public int? CopiedFromVersion { get; set; }

    public DateTimeOffset? CopiedFromCopiedAt { get; set; }

    public BigInteger? YieldNumerator { get; set; }

    public BigInteger? YieldDenominator { get; set; }

    public BigInteger? YieldNumeratorTo { get; set; }

    public BigInteger? YieldDenominatorTo { get; set; }

    public string? YieldUnit { get; set; }

    public int? PrepMinutes { get; set; }

    public int? CookMinutes { get; set; }

    public int? TotalMinutes { get; set; }

    public List<string> Notes { get; set; } = [];

    public List<string> Tags { get; set; } = [];

    public List<string> TagKeys { get; set; } = [];

    public List<IngredientGroup> IngredientGroups { get; set; } = [];

    public List<StepGroup> StepGroups { get; set; } = [];
}
