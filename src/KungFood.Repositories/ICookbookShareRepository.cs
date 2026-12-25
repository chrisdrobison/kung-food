using KungFood.Domain.CookbookSharing;

namespace KungFood.Repositories;

/// <summary>
/// Where the shares of a cookbook are kept: a link not yet used, or the household that took it. Only the hash of a token is stored.
/// Methods that name the household that has the cookbook take its id as <c>householdId</c>; the reading methods take the id of the household that reads.
/// </summary>
public interface ICookbookShareRepository
{
    /// <summary>Keeps a new link for a cookbook of the household, with the hash of its token.</summary>
    Task AddAsync(
        Guid householdId,
        CookbookShare share,
        byte[] tokenHash,
        CancellationToken cancellationToken = default
    );

    /// <summary>The shares of the household's cookbook: each household that reads it, and each link not used and not expired at <paramref name="now"/>.</summary>
    Task<IReadOnlyList<CookbookShare>> ListAsync(
        Guid householdId,
        Guid cookbookId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default
    );

    /// <summary>Deletes a share of the household's cookbook, whether a link or a household that reads it. False when the cookbook has none with that id.</summary>
    Task<bool> EndAsync(
        Guid householdId,
        Guid cookbookId,
        Guid shareId,
        CancellationToken cancellationToken = default
    );

    /// <summary>Changes what the household that reads may do. False when the household's cookbook has no share with that id.</summary>
    Task<bool> SetRoleAsync(
        Guid householdId,
        Guid cookbookId,
        Guid shareId,
        CookbookShareRole role,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Makes the household a reader of the cookbook and uses the link up; only one caller can win. Null when the hash is of no open link and
    /// of no link this household used. A household that has or reads the cookbook, by that link or another, changes nothing.
    /// </summary>
    Task<CookbookShareAcceptance?> AcceptAsync(
        Guid householdId,
        Guid accountId,
        byte[] tokenHash,
        DateTimeOffset now,
        CancellationToken cancellationToken = default
    );

    /// <summary>Which household has the cookbook that the reading household reads, and the role it has, or null when it does not read it.</summary>
    Task<CookbookShareAccess?> FindAccessAsync(
        Guid householdId,
        Guid cookbookId,
        CancellationToken cancellationToken = default
    );

    /// <summary>The cookbooks the reading household reads, by the id of the cookbook.</summary>
    Task<IReadOnlyList<CookbookShareAccess>> ListReadableAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    );

    /// <summary>The ids of the household's own cookbooks that another household has accepted, by id.</summary>
    Task<IReadOnlyList<Guid>> ListAcceptedCookbookIdsAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    );

    /// <summary>Each household that has accepted one of the household's cookbooks, with the cookbook.</summary>
    Task<IReadOnlyList<CookbookShareReader>> ListAcceptedReadersAsync(
        Guid householdId,
        CancellationToken cancellationToken = default
    );

    /// <summary>The reading household stops reading the cookbook. False when it did not.</summary>
    Task<bool> LeaveAsync(
        Guid householdId,
        Guid cookbookId,
        CancellationToken cancellationToken = default
    );
}
