namespace KungFood.Domain.Planning;

/// <summary>A recipe that passed the rules of a night, with the night points it earns there.</summary>
public sealed record WeekCandidate(ProposalRecipe Recipe, int NightPoints, MealProfile Profile);
