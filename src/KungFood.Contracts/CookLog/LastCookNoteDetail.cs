namespace KungFood.Contracts;

/// <summary>The note of the newest cook that has one.</summary>
/// <param name="Text">The note as written.</param>
/// <param name="CookedOn">The date of that cook, <c>yyyy-MM-dd</c>.</param>
public sealed record LastCookNoteDetail(string Text, DateOnly CookedOn);
