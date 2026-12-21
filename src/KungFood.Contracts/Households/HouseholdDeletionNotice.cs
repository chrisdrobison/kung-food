namespace KungFood.Contracts;

/// <summary>A household the signed-in account belonged to, which its owner deleted.</summary>
/// <param name="Id">The notice's id, to dismiss it with.</param>
/// <param name="HouseholdName">The household's name when it was deleted.</param>
/// <param name="DeletedBy">The owner's display name, else their email.</param>
/// <param name="DeletedAt">When the owner asked.</param>
public sealed record HouseholdDeletionNotice(
    Guid Id,
    string HouseholdName,
    string DeletedBy,
    DateTimeOffset DeletedAt
);
