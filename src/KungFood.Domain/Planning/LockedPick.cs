namespace KungFood.Domain.Planning;

/// <summary>A proposed pick a person kept: this recipe on this day stays when the rest of the week is asked for again.</summary>
public sealed record LockedPick(DateOnly Day, Guid RecipeId);
