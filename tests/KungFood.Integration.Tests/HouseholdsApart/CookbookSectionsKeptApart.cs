using KungFood.Domain.Cookbooks;
using KungFood.Repositories;

namespace KungFood.Integration.Tests.HouseholdsApart;

public class CookbookSectionsKeptApart
{
    private static readonly DateTimeOffset At = new(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);

    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task The_sections_of_a_cookbook_are_seen_and_changed_by_its_household_and_by_no_other_household()
    {
        await using var host = new ContractHost(System);
        var cookbooks = await host.GetAsync<ICookbookRepository>();
        var mine = await host.CreateHouseholdAsync();
        var other = await host.CreateHouseholdAsync();
        var soups = new CookbookSection(Guid.NewGuid(), "Soups", []);
        var book = new Cookbook(Guid.NewGuid(), "Weeknights", null, At, At, []);
        await cookbooks.AddAsync(mine, book);
        await cookbooks.AddSectionAsync(mine, book.Id, soups, 50, At);

        var added = await cookbooks.AddSectionAsync(
            other,
            book.Id,
            new(Guid.NewGuid(), "Bakes", []),
            50,
            At
        );
        var renamed = await cookbooks.RenameSectionAsync(other, book.Id, soups.Id, "Theirs", At);
        var removed = await cookbooks.RemoveSectionAsync(other, book.Id, soups.Id, At);
        await cookbooks.SetOrderAsync(other, book.Id, [], [], At.AddMinutes(1));

        await Assert.That(added).IsEqualTo(CookbookSectionChangeResult.Missing);
        await Assert.That(renamed).IsEqualTo(CookbookSectionChangeResult.Missing);
        await Assert.That(removed).IsFalse();
        await Assert.That(await cookbooks.FindAsync(other, book.Id)).IsNull();
        var read = await cookbooks.FindAsync(mine, book.Id);
        await Assert.That(read!.Sections.Select(s => s.Name)).IsEquivalentTo(["Soups"]);
        await Assert.That(read.UpdatedAt).IsEqualTo(At);
    }
}
