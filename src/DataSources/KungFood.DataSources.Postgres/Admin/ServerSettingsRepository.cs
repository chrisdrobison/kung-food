using KungFood.Domain.Admin;
using KungFood.Repositories;
using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres.Admin;

internal sealed class ServerSettingsRepository(KungFoodDbContext db) : IServerSettingsRepository
{
    // Every write to the ServerSettings row, and to a household's budget or storage quota, takes it.
    internal const long Lock = 0x4B46_5345_5454_0001;

    public async Task<SignUpMode> GetSignUpModeAsync(
        CancellationToken cancellationToken = default
    ) =>
        await ReadSettingsAsync(cancellationToken) is { } row
            ? ServerSettingNames.ParseSignUpMode(row.SignUpMode)
            : SignUpMode.Open;

    public Task<AdminActionResult> SetSignUpModeAsync(
        Guid adminId,
        SignUpMode mode,
        DateTimeOffset at,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInTransactionAsync(
            async () =>
            {
                // Held until the transaction ends, so two admins saving at once change and record once each.
                await db.Database.ExecuteSqlAsync(
                    $"SELECT pg_advisory_xact_lock({Lock})",
                    cancellationToken
                );
                var row = await ReadSettingsAsync(cancellationToken);
                var current = row is null
                    ? SignUpMode.Open
                    : ServerSettingNames.ParseSignUpMode(row.SignUpMode);
                if (current == mode)
                    return AdminActionResult.Unchanged;

                if (row is null)
                    db.ServerSettings.Add(
                        new ServerSettings { SignUpMode = ServerSettingNames.ToWord(mode) }
                    );
                else
                    row.SignUpMode = ServerSettingNames.ToWord(mode);

                db.AdminActions.Add(
                    new AdminAction
                    {
                        Id = Guid.NewGuid(),
                        AdminAccountId = adminId,
                        AdminEmail = await db
                            .Accounts.AsNoTracking()
                            .Where(a => a.Id == adminId)
                            .Select(a => a.Email)
                            .FirstOrDefaultAsync(cancellationToken)
                            ?? "",
                        Action =
                            mode == SignUpMode.InviteOnly
                                ? AdminActionNames.SignUpsClosed
                                : AdminActionNames.SignUpsOpened,
                        TargetKind = AdminActionNames.Server,
                        TargetId = Guid.Empty,
                        TargetName = "Sign-ups",
                        At = at,
                    }
                );
                await db.SaveChangesAsync(cancellationToken);
                return AdminActionResult.Changed;
            },
            cancellationToken
        );

    private Task<ServerSettings?> ReadSettingsAsync(CancellationToken cancellationToken) =>
        db.ServerSettings.FirstOrDefaultAsync(s => s.Id == 1, cancellationToken);
}
