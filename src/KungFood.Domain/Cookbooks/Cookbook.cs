using KungFood.Domain.Text;

namespace KungFood.Domain.Cookbooks;

/// <summary>
/// A named, ordered collection of a household's recipes. The cookbook knows its recipes; a recipe does not know its cookbooks.
/// The recipes in no section come first, then each section with its recipes. Every recipe is in the cookbook once.
/// </summary>
public sealed record Cookbook(
    Guid Id,
    string Name,
    string? Description,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<Guid> UnsectionedRecipeIds,
    IReadOnlyList<CookbookSection> Sections
)
{
    /// <summary>A cookbook with no sections: <paramref name="recipeIds"/> are all its recipes, in order.</summary>
    public Cookbook(
        Guid id,
        string name,
        string? description,
        DateTimeOffset createdAt,
        DateTimeOffset updatedAt,
        IReadOnlyList<Guid> recipeIds
    )
        : this(id, name, description, createdAt, updatedAt, recipeIds, []) { }

    public CookbookColour Colour { get; init; }

    /// <summary>The recipe a member chose for the picture; honoured only while it is in the cookbook (<see cref="CookbookCovers"/>).</summary>
    public Guid? CoverRecipeId { get; init; }

    /// <summary>What makes two names the same: <see cref="TextKey.BuildTextKey"/>, as for tags.</summary>
    public string NameKey => TextKey.BuildTextKey(Name);

    /// <summary>All the recipes in the cookbook's one order: those in no section, then each section's.</summary>
    public IReadOnlyList<Guid> RecipeIds =>
        [.. UnsectionedRecipeIds, .. Sections.SelectMany(s => s.RecipeIds)];
}
