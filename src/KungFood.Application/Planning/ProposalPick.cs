namespace KungFood.Application.Planning;

/// <summary>A recipe to put on a day.</summary>
public sealed record ProposalPick(DateOnly Day, Guid RecipeId);
