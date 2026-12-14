using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres;

internal static class DbTransactions
{
    // Joins the transaction already open on the context (Wolverine's), else opens one for the length of the work.
    public static async Task<T> InTransactionAsync<T>(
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
