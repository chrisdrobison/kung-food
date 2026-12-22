using KungFood.Domain.Cookbooks;
using KungFood.Domain.CookbookSharing;
using KungFood.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace KungFood.Integration.Tests.HouseholdsApart;

public class CookbookSharesKeptApart
{
    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task Shares_are_seen_by_the_owner_and_the_reader_and_by_no_other_household()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        var stranger = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var cookbooks = scope.ServiceProvider.GetRequiredService<ICookbookRepository>();
        var shares = scope.ServiceProvider.GetRequiredService<ICookbookShareRepository>();
        var cookbook = new Cookbook(Guid.NewGuid(), "Weeknights", null, now, now, []);
        await cookbooks.AddAsync(seeded.HouseholdA, cookbook);
        var issued = CookbookShareRules.Issue(Guid.NewGuid(), cookbook.Id, seeded.AccountA, now);
        var hash = CookbookShareRules.HashToken(issued.Token)!;
        await shares.AddAsync(seeded.HouseholdA, issued.Share, hash);

        var byStranger = await shares.AcceptAsync(
            stranger,
            Guid.NewGuid(),
            CookbookShareRules.HashToken(
                CookbookShareRules.Issue(Guid.NewGuid(), cookbook.Id, seeded.AccountA, now).Token
            )!,
            now
        );
        var accepted = await shares.AcceptAsync(seeded.HouseholdB, seeded.AccountB, hash, now);

        await Assert.That(byStranger).IsNull();
        await Assert.That(accepted!.Outcome).IsEqualTo(CookbookShareOutcome.Added);
        await Assert.That(accepted.OwnerHouseholdId).IsEqualTo(seeded.HouseholdA);
        await Assert
            .That(
                (await shares.ListAsync(seeded.HouseholdA, cookbook.Id, now))
                    .Single()
                    .SharedWithHouseholdId
            )
            .IsEqualTo(seeded.HouseholdB);
        await Assert.That(await shares.ListAsync(seeded.HouseholdB, cookbook.Id, now)).IsEmpty();
        await Assert.That(await shares.ListAsync(stranger, cookbook.Id, now)).IsEmpty();
        await Assert
            .That((await shares.FindAccessAsync(seeded.HouseholdB, cookbook.Id))!.OwnerHouseholdId)
            .IsEqualTo(seeded.HouseholdA);
        await Assert.That(await shares.FindAccessAsync(seeded.HouseholdA, cookbook.Id)).IsNull();
        await Assert.That(await shares.FindAccessAsync(stranger, cookbook.Id)).IsNull();
        await Assert.That(await shares.ListReadableAsync(stranger)).IsEmpty();
        await Assert.That(await shares.LeaveAsync(stranger, cookbook.Id)).IsFalse();
        await Assert.That(await shares.LeaveAsync(seeded.HouseholdA, cookbook.Id)).IsFalse();
        await Assert.That(await shares.EndAsync(stranger, cookbook.Id, issued.Share.Id)).IsFalse();
        await Assert.That(await shares.LeaveAsync(seeded.HouseholdB, cookbook.Id)).IsTrue();
    }
}
