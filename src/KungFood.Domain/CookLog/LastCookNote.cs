namespace KungFood.Domain.CookLog;

/// <summary>The note of the newest cook that has one, and the date it was cooked.</summary>
public sealed record LastCookNote(string Text, DateOnly CookedOn);
