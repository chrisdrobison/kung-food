namespace KungFood.Domain.Planning;

/// <summary>A recipe the proposal may pick from, with its total time in minutes when it has one.</summary>
public sealed record ProposalRecipe(Guid Id, string Title, int? TotalMinutes = null);
