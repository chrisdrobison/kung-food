using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres;

// Row-level security reads these settings. They are set inside a transaction, so they end with it and cannot outlive a use of the pooled connection.
internal static class HouseholdSession
{
    private const string Household = "kungfood.household_id";
    private const string Account = "kungfood.account_id";
    private const string InvitationTokenHash = "kungfood.invitation_token_hash";
    private const string CalendarSecretHash = "kungfood.calendar_secret_hash";
    private const string AccessTokenHash = "kungfood.access_token_hash";

    public static Task<T> InHouseholdAsync<T>(
        this KungFoodDbContext db,
        Guid householdId,
        Func<Task<T>> work,
        CancellationToken cancellationToken
    ) => RunAsync(db, Household, householdId.ToString(), householdId, work, cancellationToken);

    public static Task<T> ForAccountAsync<T>(
        this KungFoodDbContext db,
        Guid accountId,
        Func<Task<T>> work,
        CancellationToken cancellationToken
    ) => RunAsync(db, Account, accountId.ToString(), null, work, cancellationToken);

    public static Task<T> ForInvitationAsync<T>(
        this KungFoodDbContext db,
        byte[] tokenHash,
        Func<Task<T>> work,
        CancellationToken cancellationToken
    ) =>
        RunAsync(
            db,
            InvitationTokenHash,
            Convert.ToHexStringLower(tokenHash),
            null,
            work,
            cancellationToken
        );

    public static Task<T> ForCalendarSecretAsync<T>(
        this KungFoodDbContext db,
        byte[] secretHash,
        Func<Task<T>> work,
        CancellationToken cancellationToken
    ) =>
        RunAsync(
            db,
            CalendarSecretHash,
            Convert.ToHexStringLower(secretHash),
            null,
            work,
            cancellationToken
        );

    public static Task<T> ForAccessTokenAsync<T>(
        this KungFoodDbContext db,
        byte[] secretHash,
        Func<Task<T>> work,
        CancellationToken cancellationToken
    ) =>
        RunAsync(
            db,
            AccessTokenHash,
            Convert.ToHexStringLower(secretHash),
            null,
            work,
            cancellationToken
        );

    private static async Task<T> RunAsync<T>(
        KungFoodDbContext db,
        string setting,
        string value,
        Guid? household,
        Func<Task<T>> work,
        CancellationToken cancellationToken
    )
    {
        var owned = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(cancellationToken)
            : null;
        await using var _ = owned;

        await db.Database.ExecuteSqlAsync(
            $"SELECT set_config({setting}, {value}, true)",
            cancellationToken
        );
        var previous = db.CurrentHouseholdId;
        db.CurrentHouseholdId = household ?? previous;
        T result;
        try
        {
            result = await work();
        }
        finally
        {
            db.CurrentHouseholdId = previous;
        }

        if (owned is null)
            await db.Database.ExecuteSqlAsync(
                $"SELECT set_config({setting}, '', true)",
                cancellationToken
            );
        else
            await owned.CommitAsync(cancellationToken);

        return result;
    }
}
