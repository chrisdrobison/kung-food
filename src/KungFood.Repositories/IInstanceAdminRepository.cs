namespace KungFood.Repositories;

/// <summary>Where the accounts with authority over the whole server are kept.</summary>
public interface IInstanceAdminRepository
{
    /// <summary>Whether the account is an instance admin.</summary>
    Task<bool> IsAsync(Guid accountId, CancellationToken cancellationToken = default);

    /// <summary>How many accounts are instance admins.</summary>
    Task<int> CountAsync(CancellationToken cancellationToken = default);
}
