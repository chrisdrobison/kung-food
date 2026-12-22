namespace KungFood.DataSources.Postgres;

internal static class HouseholdSession
{
    /// <summary>Runs work with the household set as the context's current one.</summary>
    public static async Task<T> RunInHouseholdAsync<T>(
        this KungFoodDbContext db,
        Guid householdId,
        Func<Task<T>> work,
        CancellationToken cancellationToken
    )
    {
        var previous = db.CurrentHouseholdId;
        db.CurrentHouseholdId = householdId;
        try
        {
            return await work();
        }
        finally
        {
            db.CurrentHouseholdId = previous;
        }
    }

    public static Task<T> RunInHouseholdTransactionAsync<T>(
        this KungFoodDbContext db,
        Guid householdId,
        Func<Task<T>> work,
        CancellationToken cancellationToken
    ) =>
        db.RunInHouseholdAsync(
            householdId,
            () => db.RunInTransactionAsync(work, cancellationToken),
            cancellationToken
        );
}
