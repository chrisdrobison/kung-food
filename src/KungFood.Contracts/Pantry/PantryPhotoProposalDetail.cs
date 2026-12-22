namespace KungFood.Contracts;

/// <summary>What photos of a shelf came to. Nothing is kept: the member confirms what to put in the pantry with a separate request.</summary>
/// <param name="Foods">The catalogue foods the model named, each once.</param>
/// <param name="NotMatched">What the model named that is no catalogue food, as plain text of letters, digits, spaces and hyphens, each once.</param>
public sealed record PantryPhotoProposalDetail(
    IReadOnlyList<ProposedPantryFoodDetail> Foods,
    IReadOnlyList<string> NotMatched
);
