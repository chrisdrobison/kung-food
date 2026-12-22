using KungFood.Domain.Admin;

namespace KungFood.Repositories;

/// <summary>The audit log of what instance admins did. An entry is written by the change it records, in its transaction.</summary>
public interface IAdminActionRepository
{
    /// <summary>One page of the entries, newest first, of the admin and the target given (each optional; both means both). A page past the end is empty with the true total.</summary>
    Task<AdminActionPage> ListAsync(
        Guid? admin,
        Guid? target,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default
    );
}
