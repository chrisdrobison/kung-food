namespace KungFood.Domain.Planning;

/// <summary>A wish that a night take no more than <paramref name="Minutes"/>; it becomes that night's time limit of a proposal.</summary>
public sealed record WishNightLimit(DateOnly Day, int Minutes);
