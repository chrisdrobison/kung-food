using KungFood.Domain.Models;
using KungFood.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace KungFood.Integration.Tests.RowLevelSecurity;

public class ModelCallsUnderRowLevelSecurity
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

        var spentByA = await usage.SpendAsync(seeded.HouseholdA, new UsageMonth(Now));
        var spentByB = await usage.SpendAsync(seeded.HouseholdB, new UsageMonth(Now));

        await Assert.That(spentByA).IsEqualTo(new ModelSpend(0.0004069m, 1));
        await Assert.That(spentByB).IsEqualTo(ModelSpend.None);
        await using var app = await Databases.Open(System, Databases.AppResource);
        await Assert
            .That(await Databases.Scalar<long>(app, "SELECT count(*) FROM \"ModelCalls\""))
            .IsEqualTo(0L);
    }

    [Test]
    public async Task A_write_into_another_household_is_refused_by_the_database()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var app = await Databases.Open(System, Databases.AppResource);

        await Assert
            .That(async () =>
                await Databases.Run(
                    app,
                    "INSERT INTO \"ModelCalls\" (\"HouseholdId\", \"Id\", \"Capability\", \"Model\", \"InputTokens\", \"OutputTokens\", \"CostUsd\", \"At\", \"CalledBy\") VALUES (@household, @id, 'ExtractRecipe', 'm', 1, 1, 0.1, now(), @account)",
                    ("household", seeded.HouseholdA),
                    ("id", Guid.NewGuid()),
                    ("account", seeded.AccountA)
                )
            )
            .Throws<Npgsql.PostgresException>();
    }
}
