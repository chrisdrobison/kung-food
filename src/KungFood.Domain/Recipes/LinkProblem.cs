namespace KungFood.Domain.Recipes;

/// <summary>Why a step's link is refused: which link, which of its members, and what is wrong with it.</summary>
public sealed record LinkProblem(int Index, string Member, string Reason);
