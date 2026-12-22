using KungFood.Domain.Eaters;
using KungFood.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace KungFood.Integration.Tests.HouseholdsApart;

public class RepositoriesKeptApart
{
    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task A_repository_call_for_one_household_never_returns_the_others_rows_even_when_asked_for_them()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var eaters = scope.ServiceProvider.GetRequiredService<IEaterRepository>();

        var other = await eaters.FindAsync(seeded.HouseholdA, seeded.EaterB);
        var own = await eaters.FindAsync(seeded.HouseholdB, seeded.EaterB);
        var removed = await eaters.RemoveAsync(seeded.HouseholdA, seeded.EaterB);

        await Assert.That(other).IsNull();
        await Assert.That(own?.Name).IsEqualTo("B");
        await Assert.That(removed).IsFalse();
    }

    [Test]
    public async Task An_eater_saved_for_a_household_lands_in_that_household()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var eaters = scope.ServiceProvider.GetRequiredService<IEaterRepository>();
        var robin = new Eater(Guid.NewGuid(), "Robin", null, []);

        await eaters.SaveAsync(seeded.HouseholdA, robin);

        await using var admin = await Databases.Open(System, Databases.AdminResource);
        await Assert
            .That(
                await Databases.QueryScalarAsync<Guid>(
                    admin,
                    "SELECT \"HouseholdId\" FROM \"Eaters\" WHERE \"Id\" = @id",
                    ("id", robin.Id)
                )
            )
            .IsEqualTo(seeded.HouseholdA);
    }

    [Test]
    public async Task Membership_is_checked_for_the_household_asked_about_only()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var households = scope.ServiceProvider.GetRequiredService<IHouseholdRepository>();

        await Assert
            .That(await households.IsMemberAsync(seeded.HouseholdA, seeded.AccountA))
            .IsTrue();
        await Assert
            .That(await households.IsMemberAsync(seeded.HouseholdA, seeded.AccountB))
            .IsFalse();
        await Assert.That(await households.FindAsync(Guid.NewGuid())).IsNull();
    }

    [Test]
    public async Task An_accounts_households_are_listed_across_households_with_all_their_members()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using (var admin = await Databases.Open(System, Databases.AdminResource))
            await Databases.Run(
                admin,
                "INSERT INTO \"HouseholdMembers\" (\"HouseholdId\", \"AccountId\", \"Role\") VALUES (@household, @account, 'Member')",
                ("household", seeded.HouseholdB),
                ("account", seeded.AccountA)
            );
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var households = scope.ServiceProvider.GetRequiredService<IHouseholdRepository>();

        var ofA = await households.ListForAccountAsync(seeded.AccountA);
        var ofB = await households.ListForAccountAsync(seeded.AccountB);

        await Assert
            .That(ofA.Select(h => h.Id))
            .IsEquivalentTo([seeded.HouseholdA, seeded.HouseholdB]);
        await Assert
            .That(ofA.Single(h => h.Id == seeded.HouseholdB).Members.Select(m => m.AccountId))
            .IsEquivalentTo([seeded.AccountA, seeded.AccountB]);
        await Assert.That(ofB.Select(h => h.Id)).IsEquivalentTo([seeded.HouseholdB]);
        await Assert.That(await households.ListForAccountAsync(Guid.NewGuid())).IsEmpty();
    }
}
