namespace KungFood.DataSources.Postgres;

internal static class HouseholdSession
{
    // The query filters and the write check read the context's current household; raw SQL names it itself.
    public static async Task<T> InHouseholdAsync<T>(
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

    public static Task<T> InHouseholdTransactionAsync<T>(
        this KungFoodDbContext db,
        Guid householdId,
        Func<Task<T>> work,
        CancellationToken cancellationToken
    ) =>
        db.InHouseholdAsync(
            householdId,
            () => db.InTransactionAsync(work, cancellationToken),
            cancellationToken
        );
}
