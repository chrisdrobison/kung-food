namespace KungFood.Domain.Households;

/// <summary>What deleting a household would delete.</summary>
/// <param name="Name">The household's name.</param>
/// <param name="Members">How many accounts belong to it.</param>
/// <param name="Recipes">How many recipes it holds.</param>
/// <param name="Photos">How many recipe photos it holds.</param>
/// <param name="Bytes">What the storage ledger counts for its files.</param>
public sealed record HouseholdDeletionPreview(
    string Name,
    int Members,
    int Recipes,
    int Photos,
    long Bytes
);
