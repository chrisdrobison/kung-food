namespace KungFood.Domain.Recipes;

/// <summary>One step. <paramref name="Links"/> are ordered by start and do not overlap.</summary>
public sealed record Step(Guid Id, string Text, IReadOnlyList<IngredientLink> Links)
{
    public Step(Guid id, string text)
        : this(id, text, []) { }

    public bool Equals(Step? other) =>
        other is not null
        && Id == other.Id
        && string.Equals(Text, other.Text, StringComparison.Ordinal)
        && Links.SequenceEqual(other.Links);

    public override int GetHashCode() => HashCode.Combine(Id, Text, Links.Count);
}
