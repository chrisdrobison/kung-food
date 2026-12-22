using KungFood.Domain.Admin;

namespace KungFood.Repositories;

/// <summary>The accounts of the whole server, read for an instance admin.</summary>
public interface IAdminAccountRepository
{
    /// <summary>
    /// One page of the accounts whose email or display name contains <paramref name="search"/>, taken literally, newest first. A page past
    /// the end is empty with the true total.
    /// </summary>
    Task<AdminAccountPage> ListAsync(
        string search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default
    );
}
