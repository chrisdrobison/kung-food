using System.Reflection;
using KungFood.DataSources.Postgres;
using KungFood.DataSources.Postgres.Eaters;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace KungFood.Integration.Tests.HouseholdsApart;

/// <summary>The context's query filter and write check ([ADR 0065](../../../doc/decisions/0065-household-scoping-without-row-level-security.md)), on the context itself.</summary>
public class HouseholdFilterAlone
{
    private static readonly PropertyInfo Current = typeof(KungFoodDbContext).GetProperty(
        "CurrentHouseholdId",
        BindingFlags.Instance | BindingFlags.NonPublic
    )!;

    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task With_no_household_set_nothing_is_read()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<KungFoodDbContext>();

        await Assert.That(await db.Eaters.CountAsync()).IsEqualTo(0);
        await Assert.That(await db.Households.CountAsync()).IsEqualTo(0);
        await Assert.That(await db.HouseholdMembers.CountAsync()).IsEqualTo(0);
        await Assert
            .That(
                await db
                    .Eaters.IgnoreQueryFilters()
                    .CountAsync(e => e.Id == seeded.EaterA || e.Id == seeded.EaterB)
            )
            .IsEqualTo(2);
    }

    [Test]
    public async Task A_household_set_on_the_context_reads_its_own_rows_and_not_the_others()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<KungFoodDbContext>();
        Current.SetValue(db, seeded.HouseholdA);

        var eaters = await db.Eaters.Select(e => e.Id).ToListAsync();
        var households = await db.Households.Select(h => h.Id).ToListAsync();
        var members = await db.HouseholdMembers.Select(m => m.AccountId).ToListAsync();

        await Assert.That(eaters).IsEquivalentTo([seeded.EaterA]);
        await Assert.That(households).IsEquivalentTo([seeded.HouseholdA]);
        await Assert.That(members).IsEquivalentTo([seeded.AccountA]);
    }

    [Test]
    public async Task A_save_with_no_household_set_is_refused()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<KungFoodDbContext>();
        db.Eaters.Add(CreateEater(seeded.HouseholdA));

        var save = async () => await db.SaveChangesAsync();

        await Assert.That(save).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task A_save_of_another_households_row_is_refused_whether_it_is_added_changed_or_deleted()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<KungFoodDbContext>();
        Current.SetValue(db, seeded.HouseholdA);
        var added = CreateEater(seeded.HouseholdB);
        db.Eaters.Add(added);
        await Assert
            .That(async () => await db.SaveChangesAsync())
            .Throws<InvalidOperationException>();
        db.Entry(added).State = EntityState.Detached;

        var others = await db.Eaters.IgnoreQueryFilters().SingleAsync(e => e.Id == seeded.EaterB);
        others.Name = "Changed";
        await Assert
            .That(async () => await db.SaveChangesAsync())
            .Throws<InvalidOperationException>();
        db.Remove(others);
        await Assert
            .That(async () => await db.SaveChangesAsync())
            .Throws<InvalidOperationException>();

        await using var admin = await Databases.Open(System, Databases.AdminResource);
        await Assert
            .That(
                await Databases.QueryScalarAsync<long>(
                    admin,
                    "SELECT count(*) FROM \"Eaters\" WHERE \"Id\" = @id AND \"Name\" = 'B'",
                    ("id", seeded.EaterB)
                )
            )
            .IsEqualTo(1L);
    }

    [Test]
    public async Task A_save_of_the_set_households_own_row_goes_through()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<KungFoodDbContext>();
        Current.SetValue(db, seeded.HouseholdA);
        var eater = CreateEater(seeded.HouseholdA);
        db.Eaters.Add(eater);

        await db.SaveChangesAsync();

        await Assert.That(await db.Eaters.CountAsync(e => e.Id == eater.Id)).IsEqualTo(1);
    }

    private static Eater CreateEater(Guid household) =>
        new()
        {
            HouseholdId = household,
            Id = Guid.NewGuid(),
            Name = "Intruder",
        };
}
