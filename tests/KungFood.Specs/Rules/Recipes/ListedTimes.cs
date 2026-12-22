using KungFood.Domain.Recipes;

namespace KungFood.Specs.Rules.Recipes;

public class ListedTimes
{
    private static RecipeListing CreateListing(int? total, int? prep, int? cook) =>
        new(
            Guid.NewGuid(),
            "Stew",
            DateTimeOffset.UnixEpoch,
            TotalMinutes: total,
            PrepMinutes: prep,
            CookMinutes: cook
        );

    [Test]
    [Arguments(90, 10, 20, 90)]
    [Arguments(90, null, null, 90)]
    [Arguments(null, 10, 20, 30)]
    [Arguments(null, 10, null, null)]
    [Arguments(null, null, 20, null)]
    [Arguments(null, null, null, null)]
    public async Task A_listed_recipes_time_is_its_total_or_else_prep_plus_cook(
        int? total,
        int? prep,
        int? cook,
        int? shown
    )
    {
        var listing = CreateListing(total, prep, cook);

        await Assert.That(listing.ShownMinutes).IsEqualTo(shown);
        await Assert.That(listing.TotalMinutes).IsEqualTo(total);
    }
}
