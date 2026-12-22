using KungFood.Domain.Cookbooks;
using KungFood.Domain.PublicCookbooks;
using KungFood.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace KungFood.Integration.Tests.HouseholdsApart;

public class PublicCookbookLinksKeptApart
{
    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task A_household_never_sees_or_ends_the_link_of_another_and_only_the_token_finds_it_without_one()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        var now = DateTimeOffset.UtcNow;
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var cookbooks = scope.ServiceProvider.GetRequiredService<ICookbookRepository>();
        var links = scope.ServiceProvider.GetRequiredService<IPublicCookbookLinkRepository>();
        var cookbook = new Cookbook(Guid.NewGuid(), "Weeknights", null, now, now, []);
        await cookbooks.AddAsync(seeded.HouseholdA, cookbook);
        var token = PublicCookbookRules.GenerateToken();
        await links.TurnOnAsync(seeded.HouseholdA, cookbook.Id, seeded.AccountA, token, now);

        var theirs = await links.FindAsync(seeded.HouseholdB, cookbook.Id);
        var ended = await links.TurnOffAsync(seeded.HouseholdB, cookbook.Id);
        var found = await links.FindByTokenAsync(token);
        var unknown = await links.FindByTokenAsync(PublicCookbookRules.GenerateToken());

        await Assert.That(theirs).IsNull();
        await Assert.That(ended).IsFalse();
        await Assert
            .That(found)
            .IsEqualTo(new PublicCookbookAccess(seeded.HouseholdA, cookbook.Id));
        await Assert.That(unknown).IsNull();
        await Assert
            .That((await links.FindAsync(seeded.HouseholdA, cookbook.Id))!.Token)
            .IsEqualTo(token);
        await Assert.That(await links.TurnOffAsync(seeded.HouseholdA, cookbook.Id)).IsTrue();
        await Assert.That(await links.FindByTokenAsync(token)).IsNull();
    }
}
