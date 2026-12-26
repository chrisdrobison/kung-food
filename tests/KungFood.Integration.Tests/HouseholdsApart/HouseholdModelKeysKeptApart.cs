using KungFood.Domain.Models;
using KungFood.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace KungFood.Integration.Tests.HouseholdsApart;

public class HouseholdModelKeysKeptApart
{
    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task A_repository_call_for_one_household_never_sees_or_removes_the_key_of_another()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var keys = scope.ServiceProvider.GetRequiredService<IHouseholdModelKeyRepository>();
        HouseholdModelKey.TryMake(
            HouseholdModelProvider.Anthropic,
            new ModelKeySecret("test-key-not-real"),
            null,
            null,
            null,
            out var key
        );
        await keys.SaveAsync(seeded.HouseholdA, key!, DateTimeOffset.UtcNow);

        var theirs = await keys.FindAsync(seeded.HouseholdB);
        await keys.RemoveAsync(seeded.HouseholdB);

        await Assert.That(theirs).IsNull();
        await Assert
            .That((await keys.FindAsync(seeded.HouseholdA))!.Key!.Secret!.Value)
            .IsEqualTo("test-key-not-real");
    }
}
