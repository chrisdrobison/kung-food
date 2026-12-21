namespace KungFood.Domain.Households;

/// <summary>What an account is told about a household its owner deleted.</summary>
/// <param name="Id">The notice's id.</param>
/// <param name="HouseholdName">The household's name when it was deleted.</param>
/// <param name="DeletedBy">The owner's display name, else their email, when they asked.</param>
/// <param name="DeletedAt">When the owner asked.</param>
public sealed record HouseholdDeletionNotice(
    Guid Id,
    string HouseholdName,
    string DeletedBy,
    DateTimeOffset DeletedAt
);
