namespace KungFood.Domain.Pantry;

/// <summary>What photos of a shelf came to: foods to confirm, and the names that matched no catalogue food as plain text.</summary>
public sealed record PantryPhotoProposal(
    IReadOnlyList<PantryPhotoFood> Foods,
    IReadOnlyList<string> NotMatched
);
