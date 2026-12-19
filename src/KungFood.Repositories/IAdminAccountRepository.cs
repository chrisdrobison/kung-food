using KungFood.Domain.Admin;

namespace KungFood.Repositories;

/// <summary>The accounts of the whole server, read for an instance admin.</summary>
public interface IAdminAccountRepository
{
    /// <summary>One page of the accounts whose email or display name contains <paramref name="search"/>, ignoring case and reading <c>%</c>, <c>_</c> and <c>\</c> literally (all of them when it is empty), newest first, unknown creation times last, then by email. Each with its households and the role in each, never what is inside them. A page past the end is empty with the true total.</summary>
    Task<AdminAccountPage> ListAsync(
        string search,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default
    );
}
