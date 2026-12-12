namespace KungFood.Application.Planning;

/// <summary>
/// A recipe to put on a day. <paramref name="Scale"/> is an exact fraction or decimal as typed ("3/2", "0.5"), scale 1 when null;
/// <paramref name="EaterIds"/> null means everyone in the household; <paramref name="Note"/> is optional.
/// </summary>
public sealed record ProposalPick(
    DateOnly Day,
    Guid RecipeId,
    string? Scale = null,
    IReadOnlyList<Guid>? EaterIds = null,
    string? Note = null
);
