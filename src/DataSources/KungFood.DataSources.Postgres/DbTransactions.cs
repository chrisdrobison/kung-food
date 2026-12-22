using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres;

internal static class DbTransactions
{
    /// <summary>Runs the work in the context's open transaction, else in a new one.</summary>
    public static async Task<T> RunInTransactionAsync<T>(
        this KungFoodDbContext db,
        Func<Task<T>> work,
        CancellationToken cancellationToken
    )
    {
        if (db.Database.CurrentTransaction is not null)
            return await work();

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var result = await work();
        await transaction.CommitAsync(cancellationToken);
        return result;
    }
}
