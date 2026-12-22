using System.Text;
using FluentResults;
using KungFood.Application.Archives;
using KungFood.Application.Cookbooks;
using KungFood.Domain.Archives;
using KungFood.Domain.Cookbooks;
using KungFood.Domain.Households;
using KungFood.Integration.Tests.Cookbooks;
using KungFood.Integration.Tests.Export;
using KungFood.Integration.Tests.UseCases;
using TUnit.Assertions.Enums;
using static KungFood.Integration.Tests.Export.ExportScenes;

namespace KungFood.Integration.Tests.Archives;

/// <summary>Cookbook sections carried through download and restore (issue 378, scenario 11).</summary>
public class CarryingCookbookSections
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private async Task<(Caller Sam, Caller Lee, byte[] Zip, ReadArchive Original)> StartAsync()
    {
        var (sam, lee) = await App.CreateTwoHouseholdsAsync();
        App.Clock.Set(Today);
        var cookbook = await App.MakeCookbook(sam, "Weeknights");
        var recipes = new List<KungFood.Domain.Recipes.Recipe>();
        foreach (var title in new[] { "Pie", "Toast", "Rice", "Stew" })
            recipes.Add(await App.Make(sam, title));
        foreach (var recipe in recipes)
            await App.Add(sam, cookbook, recipe);
        var soups = await App.MakeSection(sam, cookbook, "Soups");
        var bakes = await App.MakeSection(sam, cookbook, "Bakes");
        var sides = await App.MakeSection(sam, cookbook, "Sides");
        await App.SetCookbookOrderAsync(
            sam,
            cookbook,
            [recipes[2].Id],
            (soups, [recipes[0].Id, recipes[3].Id]),
            (bakes, []),
            (sides, [recipes[1].Id])
        );
        var original = await App.Download(sam);
        return (sam, lee, ArchiveFiles.Zip(original), original);
    }

    private async Task<string> DescribeLayoutAsync(Caller who)
    {
        var listed = await App.ListCookbooksAsync(who);
        var opened = (
            await App.Send<Result<CookbookContents>>(new GetCookbook(who, listed.Single().Id))
        ).Value;
        string Titles(IEnumerable<Guid> ids) =>
            string.Join("+", ids.Select(id => opened.Recipes.Single(r => r.Id == id).Title));
        return $"[{Titles(opened.Cookbook.UnsectionedRecipeIds)}] "
            + string.Join(
                " ",
                opened.Cookbook.Sections.Select(s => $"{s.Name}:[{Titles(s.RecipeIds)}]")
            );
    }

    [Test]
    public async Task A_cookbook_with_sections_one_of_them_empty_comes_back_with_the_same_sections_order_and_recipes_and_new_ids()
    {
        var (sam, lee, zip, original) = await StartAsync();

        var restore = await App.BringInArchiveAsync(lee, zip);

        await Assert.That(restore.Status).IsEqualTo(ArchiveRestoreStatus.Done);
        await Assert.That(restore.Summary!.Unreadable).IsEmpty();
        await Assert
            .That(await DescribeLayoutAsync(lee))
            .IsEqualTo("[Rice] Soups:[Pie+Stew] Bakes:[] Sides:[Toast]");
        await Assert.That(await DescribeLayoutAsync(sam)).IsEqualTo(await DescribeLayoutAsync(lee));
        var book = original.ReadJson("cookbooks.json").GetProperty("cookbooks")[0];
        await Assert
            .That(book.GetProperty("sections").EnumerateArray().Select(s => s.GetString()!))
            .IsEquivalentTo(["Soups", "Bakes", "Sides"], CollectionOrdering.Matching);
        await Assert
            .That(
                book.GetProperty("recipes")
                    .EnumerateArray()
                    .Select(r => r.TryGetProperty("section", out var s) ? s.GetString()! : "")
            )
            .IsEquivalentTo(["", "Soups", "Soups", "Sides"], CollectionOrdering.Matching);
        var samSections = (
            await App.GetStoredCookbookByIdAsync(
                sam,
                (await App.ListCookbooksAsync(sam)).Single().Id
            )
        ).Sections;
        var leeSections = (
            await App.GetStoredCookbookByIdAsync(
                lee,
                (await App.ListCookbooksAsync(lee)).Single().Id
            )
        ).Sections;
        await Assert
            .That(leeSections.Select(s => s.Id).Intersect(samSections.Select(s => s.Id)))
            .IsEmpty();
    }

    [Test]
    public async Task An_archive_made_before_sections_comes_back_with_no_sections_and_a_cookbook_without_sections_writes_none()
    {
        var (sam, lee, _, original) = await StartAsync();
        var plain = await App.MakeCookbook(sam, "Plain");
        var written = (await App.Download(sam))
            .ReadJson("cookbooks.json")
            .GetProperty("cookbooks")
            .EnumerateArray()
            .Single(c => c.GetProperty("name").GetString() == "Plain");
        var old = ArchiveFiles.Zip([
            .. original
                .Paths.Where(p => p != "cookbooks.json")
                .Select(p => (p, original.ReadBytes(p))),
            (
                "cookbooks.json",
                Encoding.UTF8.GetBytes(
                    $$"""{"formatVersion":1,"cookbooks":[{"id":"{{plain.Id}}","name":"Plain","recipes":[]},{"name":"Old","recipes":[{"path":"{{original.Paths.First(p => p.StartsWith("recipes/"))}}"}]}]}"""
                )
            ),
        ]);

        var restore = await App.BringInArchiveAsync(lee, old);

        await Assert.That(restore.Status).IsEqualTo(ArchiveRestoreStatus.Done);
        var cookbooks = await App.ListCookbooksAsync(lee);
        foreach (var listed in cookbooks)
            await Assert
                .That((await App.GetStoredCookbookByIdAsync(lee, listed.Id)).Sections)
                .IsEmpty();
        await Assert
            .That(cookbooks.Select(c => c.Name))
            .IsEquivalentTo(["Old", "Plain"], CollectionOrdering.Matching);
        await Assert.That(written.TryGetProperty("sections", out _)).IsFalse();
    }

    [Test]
    public async Task A_section_name_that_breaks_a_rule_repeats_or_is_over_fifty_is_left_out_and_its_recipes_go_in_no_section()
    {
        var (_, lee, _, original) = await StartAsync();
        var paths = original.Paths.Where(p => p.StartsWith("recipes/")).Take(4).ToList();
        var names = new List<string> { "Soups", "soups", " ", new('x', 81), "Bakes" };
        names.AddRange(Enumerable.Range(1, 60).Select(n => $"Extra {n}"));
        var recipes = string.Join(
            ",",
            new[]
            {
                (paths[0], "Soups"),
                (paths[1], "SOUPS"),
                (paths[2], " "),
                (paths[3], "Extra 55"),
            }.Select(r => $$"""{"path":"{{r.Item1}}","section":"{{r.Item2}}"}""")
        );
        var json =
            $$"""{"formatVersion":1,"cookbooks":[{"name":"Odd","sections":[{{string.Join(",", names.Select(n => $"\"{n}\""))}}],"recipes":[{{recipes}}]}]}""";
        var zip = ArchiveFiles.Zip([
            .. original
                .Paths.Where(p => p != "cookbooks.json")
                .Select(p => (p, original.ReadBytes(p))),
            ("cookbooks.json", Encoding.UTF8.GetBytes(json)),
        ]);

        var restore = await App.BringInArchiveAsync(lee, zip);

        await Assert.That(restore.Status).IsEqualTo(ArchiveRestoreStatus.Done);
        var stored = await App.GetStoredCookbookByIdAsync(
            lee,
            (await App.ListCookbooksAsync(lee)).Single().Id
        );
        await Assert.That(stored.Sections.Count).IsEqualTo(CookbookRules.MaxSections);
        await Assert
            .That(stored.Sections.Select(s => s.Name).Take(2))
            .IsEquivalentTo(["Soups", "Bakes"], CollectionOrdering.Matching);
        await Assert.That(stored.Sections[0].RecipeIds.Count).IsEqualTo(2);
        await Assert.That(stored.UnsectionedRecipeIds.Count).IsEqualTo(2);
        await Assert.That(restore.Summary!.Unreadable.Count).IsEqualTo(1);
    }

    [Test]
    public async Task A_cookbook_the_household_already_has_keeps_its_own_sections_and_recipes_it_lacked_go_in_no_section()
    {
        var (_, lee, zip, _) = await StartAsync();
        var own = await App.MakeCookbook(lee, "weeknights");
        var mine = await App.Make(lee, "Mine");
        await App.Add(lee, own, mine);
        var ownSection = await App.MakeSection(lee, own, "Mains");
        await App.SetCookbookOrderAsync(lee, own, [], (ownSection, [mine.Id]));

        var restore = await App.BringInArchiveAsync(lee, zip);

        await Assert.That(restore.Status).IsEqualTo(ArchiveRestoreStatus.Done);
        var stored = await App.GetStoredCookbookAsync(lee, own);
        await Assert.That(stored.Sections.JoinSectionNames()).IsEqualTo("Mains");
        await Assert.That(stored.Sections[0].RecipeIds).IsEquivalentTo([mine.Id]);
        await Assert.That(stored.UnsectionedRecipeIds.Count).IsEqualTo(4);
    }
}
