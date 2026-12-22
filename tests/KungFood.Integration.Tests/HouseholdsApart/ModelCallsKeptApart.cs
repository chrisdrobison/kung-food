using KungFood.Domain.Models;
using KungFood.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace KungFood.Integration.Tests.HouseholdsApart;

public class ModelCallsKeptApart
{
    private static readonly DateTimeOffset Now = new(2026, 12, 8, 9, 0, 0, TimeSpan.Zero);

    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task A_call_reads_back_exactly_and_a_filterless_query_sees_no_other_households_calls()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var usage = scope.ServiceProvider.GetRequiredService<IModelUsageRepository>();
        await usage.AddAsync(
            seeded.HouseholdA,
            new ModelCall(
                Guid.NewGuid(),
                ModelCapability.ExtractRecipe,
                "global.anthropic.claude-haiku-5-5",
                1_234,
                567,
                0.0004069m,
                Now,
                seeded.AccountA
            )
        );

        var spentByA = await usage.GetSpendAsync(seeded.HouseholdA, new UsageMonth(Now));
        var spentByB = await usage.GetSpendAsync(seeded.HouseholdB, new UsageMonth(Now));

        await Assert.That(spentByA).IsEqualTo(new ModelSpend(0.0004069m, 1));
        await Assert.That(spentByB).IsEqualTo(ModelSpend.None);
    }
}
