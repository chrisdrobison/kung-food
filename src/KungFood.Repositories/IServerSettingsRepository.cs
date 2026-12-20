using KungFood.Domain.Admin;

namespace KungFood.Repositories;

/// <summary>Where the settings of the whole server are kept, one value each.</summary>
public interface IServerSettingsRepository
{
    /// <summary>Who may create an account. Open when it was never set.</summary>
    Task<SignUpMode> SignUpModeAsync(CancellationToken cancellationToken = default);

    /// <summary>Keeps the mode and records who changed it at <paramref name="at"/> in the same transaction. Returns <see cref="AdminChange.Unchanged"/>, recording nothing, when the server already has that mode.</summary>
    Task<AdminChange> SetSignUpModeAsync(
        Guid adminId,
        SignUpMode mode,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    );
}
