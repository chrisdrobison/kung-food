using KungFood.Domain.Text;

namespace KungFood.Domain.Cookbooks;

/// <summary>
/// A named, ordered collection of a household's recipes. The cookbook knows its recipes; a recipe does not know its cookbooks.
/// <paramref name="RecipeIds"/> are in the cookbook's own order, without repeats.
/// </summary>
public sealed record Cookbook(
    Guid Id,
    string Name,
    string? Description,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<Guid> RecipeIds
)
{
    /// <summary>What makes two names the same: <see cref="TextKey.Of"/>, as for tags.</summary>
    public string NameKey => TextKey.Of(Name);
}
