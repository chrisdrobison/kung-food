namespace KungFood.Domain.Shopping;

/// <summary>One entry of a batch: <paramref name="Text"/> for an add, <paramref name="ItemId"/> as text for the others.</summary>
public sealed record ShoppingChange(
    ShoppingChangeKind Kind,
    string? Text = null,
    string? ItemId = null
);
