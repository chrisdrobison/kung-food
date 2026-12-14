using System.Diagnostics.CodeAnalysis;

namespace KungFood.Domain.Imports;

/// <summary>What a Paprika file held: the recipes that could be read, in the file's order, and the entries that could not; or the reason the whole file was refused.</summary>
public sealed record PaprikaFileOutcome
{
    private PaprikaFileOutcome(
        IReadOnlyList<PaprikaRecipe> recipes,
        IReadOnlyList<SkippedEntry> skipped,
        ImportFailure? failure
    )
    {
        Recipes = recipes;
        Skipped = skipped;
        Failure = failure;
    }

    public IReadOnlyList<PaprikaRecipe> Recipes { get; }

    public IReadOnlyList<SkippedEntry> Skipped { get; }

    public ImportFailure? Failure { get; }

    [MemberNotNullWhen(true, nameof(Failure))]
    public bool IsFailed => Failure is not null;

    public static PaprikaFileOutcome Read(
        IReadOnlyList<PaprikaRecipe> recipes,
        IReadOnlyList<SkippedEntry> skipped
    ) => new(recipes, skipped, null);

    public static PaprikaFileOutcome Failed(ImportFailure failure) => new([], [], failure);
}
