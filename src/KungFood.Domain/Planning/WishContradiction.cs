namespace KungFood.Domain.Planning;

/// <summary>Wishes that cannot all be met, by their places in <see cref="WeekWishes.Preferences"/>.</summary>
public sealed record WishContradiction(WishContradictionKind Kind, IReadOnlyList<int> Preferences);
