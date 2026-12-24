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

    /// <summary>The names of those of the households that exist, by household id. Nothing else of them is read.</summary>
    Task<IReadOnlyDictionary<Guid, string>> ListNamesByIdsAsync(
        IReadOnlyCollection<Guid> householdIds,
        CancellationToken cancellationToken = default
    );

    /// <summary>Whether the account is a member of the household. False for an account an admin has disabled, so every access check built on it refuses that account.</summary>
    Task<bool> IsMemberAsync(
        Guid householdId,
        Guid accountId,
        CancellationToken cancellationToken = default
    );

    /// <summary>Whether an instance admin has suspended the household. False when there is no such household.</summary>
    Task<bool> IsSuspendedAsync(Guid householdId, CancellationToken cancellationToken = default);

    /// <summary>Every household the account is a member of, in a stable order.</summary>
    Task<IReadOnlyList<Household>> ListForAccountAsync(
        Guid accountId,
        CancellationToken cancellationToken = default
    );

    /// <summary>Keeps <paramref name="household"/>, owned by the account, unless the account already belongs to a household. Two at once keep one. Answers whether it was kept.</summary>
    Task<bool> StartIfNoneAsync(
        Guid accountId,
        Household household,
        CancellationToken cancellationToken = default
    );

    /// <summary>Keeps a new name for the household. Does nothing when there is no such household.</summary>
    Task RenameAsync(Guid householdId, string name, CancellationToken cancellationToken = default);

    /// <summary>Makes a member of the household an owner. Does nothing for an account that is not a member.</summary>
    Task MakeOwnerAsync(
        Guid householdId,
        Guid accountId,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Makes an owner a member, unless no other owner would remain, which is checked with the household locked.
    /// Answers whether the owner stepped down.
    /// </summary>
    Task<bool> StepDownAsync(
        Guid householdId,
        Guid accountId,
        CancellationToken cancellationToken = default
    );
}
