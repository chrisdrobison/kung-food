namespace KungFood.Domain.Cookbooks;

/// <summary>Two different recipes, in no order: the pair of A and B equals the pair of B and A.</summary>
public sealed record RecipePair
{
    public RecipePair(Guid one, Guid other)
    {
        (First, Second) = one.CompareTo(other) <= 0 ? (one, other) : (other, one);
    }

    public Guid First { get; }

    public Guid Second { get; }
}
