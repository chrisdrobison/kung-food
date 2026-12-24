using System.Text;
using FluentResults;
using KungFood.Application.Cookbooks;
using KungFood.Domain.Archives;
using KungFood.Domain.Cookbooks;
using KungFood.Domain.Households;
using KungFood.Integration.Tests.Cookbooks;
using KungFood.Integration.Tests.Export;
using KungFood.Integration.Tests.UseCases;
using static KungFood.Integration.Tests.Export.ExportScenes;

namespace KungFood.Integration.Tests.Archives;

public class CarryingCookbookCovers
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private async Task<(Caller Sam, Caller Lee, ReadArchive Original)> StartAsync()
    {
        var (sam, lee) = await App.CreateTwoHouseholdsAsync();
        App.Clock.Set(Today);
        var cookbook = await App.MakeCookbook(sam, "Weeknights");
        var pie = await App.Make(sam, "Pie");
        var stew = await App.Make(sam, "Stew");
        await App.Add(sam, cookbook, pie);
        await App.Add(sam, cookbook, stew);
        await App.Send<Result>(new SetCookbookCover(sam, cookbook.Id, stew.Id));
        await App.Send<Result<CookbookListing>>(
            new UpdateCookbook(sam, cookbook.Id, "Weeknights", null, CookbookColour.Plum)
        );
        return (sam, lee, await App.Download(sam));
    }

    private static byte[] ZipWithCookbooks(ReadArchive original, string cookbooks) =>
        ArchiveFiles.Zip([
            .. original
                .Paths.Where(p => p != "cookbooks.json")
                .Select(p => (p, original.ReadBytes(p))),
            ("cookbooks.json", Encoding.UTF8.GetBytes(cookbooks)),
        ]);

    [Test]
    public async Task A_cookbooks_colour_and_chosen_cover_come_back_and_a_cookbook_already_there_keeps_its_own()
    {
        var (sam, lee, original) = await StartAsync();
        var (kim, _) = await App.CreateTwoHouseholdsAsync();
        var own = await App.MakeCookbook(kim, "Weeknights");

        var restored = await App.BringInArchiveAsync(lee, ArchiveFiles.Zip(original));
        var merged = await App.BringInArchiveAsync(kim, ArchiveFiles.Zip(original));

        await Assert.That(restored.Status).IsEqualTo(ArchiveRestoreStatus.Done);
        await Assert.That(merged.Status).IsEqualTo(ArchiveRestoreStatus.Done);
        var listed = (await App.ListCookbooksAsync(lee)).Single();
        await Assert.That(listed.Colour).IsEqualTo(CookbookColour.Plum);
        await Assert.That((listed.Cover!.Title, listed.Cover.Chosen)).IsEqualTo(("Stew", true));
        var kept = await App.GetStoredCookbookAsync(kim, own);
        await Assert.That(kept.Colour).IsEqualTo(CookbookColour.Green);
        await Assert.That(kept.CoverRecipeId).IsNull();
        await Assert.That(kept.RecipeIds.Count).IsEqualTo(2);
    }

    [Test]
    public async Task A_cookbook_with_no_colour_or_an_unknown_one_gets_the_least_used_and_only_the_first_true_cover_counts()
    {
        var (_, lee, original) = await StartAsync();
        await App.MakeCookbook(lee, "Mine");
        var paths = original.Paths.Where(p => p.StartsWith("recipes/")).Order().ToList();
        var recipes = $$"""
            [{"path":"{{paths[0]}}","cover":"true"},{"path":"{{paths[1]}}","cover":true}]
            """;
        var zip = ZipWithCookbooks(
            original,
            $$"""
            {"formatVersion":1,"cookbooks":[
              {"name":"Old","recipes":{{recipes}}},
              {"name":"Unknown","colour":"Teal","recipes":[{"path":"{{paths[
                0
            ]}}","cover":true},{"path":"{{paths[1]}}","cover":true}]},
              {"name":"Number","colour":5,"recipes":[{"path":"{{paths[0]}}","cover":1}]}
            ]}
            """
        );

        var restore = await App.BringInArchiveAsync(lee, zip);

        await Assert.That(restore.Status).IsEqualTo(ArchiveRestoreStatus.Done);
        await Assert.That(restore.Summary!.Unreadable).IsEmpty();
        var books = (await App.ListCookbooksAsync(lee)).ToDictionary(c => c.Name);
        await Assert.That(books["Old"].Colour).IsEqualTo(CookbookColour.Rust);
        await Assert.That(books["Unknown"].Colour).IsEqualTo(CookbookColour.Saffron);
        await Assert.That(books["Number"].Colour).IsEqualTo(CookbookColour.Blue);
        async Task<Guid?> ReadChosenAsync(string name) =>
            (await App.GetStoredCookbookByIdAsync(lee, books[name].Id)).CoverRecipeId;
        var old = await App.GetStoredCookbookByIdAsync(lee, books["Old"].Id);
        var unknown = await App.GetStoredCookbookByIdAsync(lee, books["Unknown"].Id);
        await Assert.That(await ReadChosenAsync("Old")).IsEqualTo(old.RecipeIds[1]);
        await Assert.That(await ReadChosenAsync("Unknown")).IsEqualTo(unknown.RecipeIds[0]);
        await Assert.That(await ReadChosenAsync("Number")).IsNull();
    }
}
