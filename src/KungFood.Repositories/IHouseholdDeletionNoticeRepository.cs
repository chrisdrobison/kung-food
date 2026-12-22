using KungFood.Domain.Households;

namespace KungFood.Repositories;

/// <summary>What accounts are told about households their owners deleted.</summary>
public interface IHouseholdDeletionNoticeRepository
{
    /// <summary>The account's notices, newest first.</summary>
    Task<IReadOnlyList<HouseholdDeletionNotice>> ListAsync(
        Guid accountId,
        CancellationToken cancellationToken = default
    );

    /// <summary>Removes the notice when it is the account's; does nothing otherwise.</summary>
    Task DismissAsync(Guid accountId, Guid noticeId, CancellationToken cancellationToken = default);
}
