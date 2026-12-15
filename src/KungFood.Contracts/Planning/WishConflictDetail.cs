namespace KungFood.Contracts;

/// <summary>Wishes that disagree.</summary>
/// <param name="Kind">How they disagree.</param>
/// <param name="Preferences">Their places in the answer's `preferences`.</param>
public sealed record WishConflictDetail(WishConflictKind Kind, IReadOnlyList<int> Preferences);
