using KungFood.Domain.Models;
using KungFood.Repositories;
using Microsoft.EntityFrameworkCore;

namespace KungFood.DataSources.Postgres.Models;

internal sealed class ModelUsageRepository(KungFoodDbContext db) : IModelUsageRepository
{
    public Task AddAsync(
        Guid householdId,
        Domain.Models.ModelCall call,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInHouseholdAsync(
            householdId,
            async () =>
            {
                db.ModelCalls.Add(
                    new ModelCall
                    {
                        HouseholdId = householdId,
                        Id = call.Id,
                        Capability = call.Capability,
                        Model = call.Model,
                        InputTokens = call.InputTokens,
                        OutputTokens = call.OutputTokens,
                        CostUsd = call.CostUsd,
                        At = call.At.ToUniversalTime(),
                        CalledBy = call.CalledBy,
                    }
                );
                return await db.SaveChangesAsync(cancellationToken);
            },
            cancellationToken
        );

    public Task<ModelSpend> GetSpendAsync(
        Guid householdId,
        UsageMonth month,
        CancellationToken cancellationToken = default
    ) =>
        db.RunInHouseholdAsync(
            householdId,
            async () =>
            {
                var inMonth = db
                    .ModelCalls.AsNoTracking()
                    .Where(c =>
                        c.HouseholdId == householdId && c.At >= month.Start && c.At < month.End
                    );
                var cost = await inMonth.SumAsync(c => (decimal?)c.CostUsd, cancellationToken);
                var calls = await inMonth.CountAsync(cancellationToken);
                return new ModelSpend(cost ?? 0m, calls);
            },
            cancellationToken
        );
}
