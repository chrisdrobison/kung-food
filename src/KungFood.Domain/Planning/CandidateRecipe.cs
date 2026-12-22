namespace KungFood.Domain.Planning;

/// <summary>A recipe the proposal may pick from, with its total time in minutes when it has one and its tags as typed.</summary>
public sealed record CandidateRecipe(
    Guid Id,
    string Title,
    int? TotalMinutes = null,
    IReadOnlyList<string>? Tags = null
);
