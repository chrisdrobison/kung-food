namespace KungFood.Contracts;

/// <summary>That the signed-in person has looked at a cookbook's activity.</summary>
/// <param name="Through">The time of the newest entry they saw, as the activity gave it. A time in the future counts as now, and a time earlier than the one kept changes nothing.</param>
public sealed record CookbookActivitySeen(DateTimeOffset Through);
