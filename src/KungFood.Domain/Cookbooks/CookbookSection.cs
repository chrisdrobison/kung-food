using KungFood.Domain.Text;

namespace KungFood.Domain.Cookbooks;

/// <summary>A named run of a cookbook's recipes. <paramref name="RecipeIds"/> are in the section's order, without repeats.</summary>
public sealed record CookbookSection(Guid Id, string Name, IReadOnlyList<Guid> RecipeIds)
{
    /// <summary>What makes two section names of one cookbook the same: <see cref="TextKey.BuildTextKey"/>, as for the cookbook's own name.</summary>
    public string NameKey => TextKey.BuildTextKey(Name);
}
