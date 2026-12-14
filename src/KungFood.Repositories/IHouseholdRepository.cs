using KungFood.Domain.Households;

namespace KungFood.Repositories;

/// <summary>
/// Where households and their members are kept. A household is created with the account that owns it,
/// by <see cref="IAccountRepository.RegisterAsync"/>.
/// </summary>
public interface IHouseholdRepository
{
    /// <summary>The household with this id and its members, or null when there is none.</summary>
    Task<Household?> FindAsync(Guid householdId, CancellationToken cancellationToken = default);

    /// <summary>Whether the account is a member of the household.</summary>
    Task<bool> IsMemberAsync(
        Guid householdId,
        Guid accountId,
        CancellationToken cancellationToken = default
    );

    /// <summary>Every household the account is a member of, in a stable order.</summary>
    Task<IReadOnlyList<Household>> ForAccountAsync(
        Guid accountId,
        CancellationToken cancellationToken = default
    );

    /// <summary>Keeps a new name for the household. Does nothing when there is no such household.</summary>
    Task RenameAsync(Guid householdId, string name, CancellationToken cancellationToken = default);
}
