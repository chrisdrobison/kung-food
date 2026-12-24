using FluentResults;
using KungFood.Application.Cookbooks;
using KungFood.Application.CookbookSharing;
using KungFood.Domain.Cookbooks;
using KungFood.Domain.CookbookSharing;
using KungFood.Domain.CookLog;
using KungFood.Integration.Tests.Cookbooks;
using KungFood.Integration.Tests.CookLog;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.CookbookSharing;

public class ShowingSharedCookbooksAsCovers
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task The_reader_sees_the_owners_colour_and_chosen_cover_but_never_the_owners_cooking()
    {
        var (sam, lee) = await App.CreateTwoHouseholdsAsync();
        App.Clock.Set(CookLogScenes.Noon);
        var eater = await App.AddEater(sam, "Kim");
        var cookbook = await App.ShareCookbookAsync(sam, lee, "Weeknights", "Pie");
        var stew = await App.MakeRecipe(sam, "Stew");
        await App.Add(sam, cookbook, stew);
        await App.Send<Result>(new SetCookbookCover(sam, cookbook.Id, stew.Id));
        await App.Send<Result<CookbookListing>>(
            new UpdateCookbook(sam, cookbook.Id, "Weeknights", null, CookbookColour.Blue)
        );
        await App.RecordSuccessfullyAsync(
            sam,
            stew,
            CookLogScenes.CreateCookLogDraft(
                verdicts: CookLogScenes.CreateVerdictDraft(eater.Id, Verdict.Liked)
            )
        );

        var listed = (
            await App.Send<IReadOnlyList<SharedCookbookListing>>(new ListSharedCookbooks(lee))
        ).Single();
        var read = await App.ReadAsync(lee, cookbook);

        await Assert.That(listed.Colour).IsEqualTo(CookbookColour.Blue);
        await Assert.That(listed.Cover).IsEqualTo(new CookbookCover(stew.Id, "Stew", null, true));
        await Assert.That(read.Recipes.Count).IsEqualTo(2);
        await Assert.That(read.Recipes.Where(r => r.LastCookedOn is not null)).IsEmpty();
        await Assert.That(read.Recipes.Where(r => r.Verdicts is not null)).IsEmpty();
    }
}
