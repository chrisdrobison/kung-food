using KungFood.Domain.PublicCookbooks;

namespace KungFood.Repositories;

/// <summary>Where the public links of a household's cookbooks are kept: one per cookbook, the token itself.</summary>
public interface IPublicCookbookLinkRepository
{
    /// <summary>The cookbook's link, or null when it is off.</summary>
    Task<PublicCookbookLink?> FindAsync(
        Guid householdId,
        Guid cookbookId,
        CancellationToken cancellationToken = default
    );

    /// <summary>Makes the cookbook's link with this token, or answers the one it has. Two callers at once get the same link.</summary>
    Task<PublicCookbookLink> TurnOnAsync(
        Guid householdId,
        Guid cookbookId,
        Guid createdBy,
        string token,
        DateTimeOffset now,
        CancellationToken cancellationToken = default
    );

    /// <summary>Deletes the cookbook's link. False when it had none.</summary>
    Task<bool> TurnOffAsync(
        Guid householdId,
        Guid cookbookId,
        CancellationToken cancellationToken = default
    );

    /// <summary>The household and cookbook the token opens, found before any household is known. Null for a token no link has.</summary>
    Task<PublicCookbookAccess?> FindByTokenAsync(
        string token,
        CancellationToken cancellationToken = default
    );
}
