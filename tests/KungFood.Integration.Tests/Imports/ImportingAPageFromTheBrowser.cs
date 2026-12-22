using System.Security.Cryptography;
using System.Text;
using FluentResults;
using KungFood.Application.Imports;
using KungFood.Domain.Blobs;
using KungFood.Domain.Imports;
using KungFood.Integration.Tests.UseCases;
using KungFood.Repositories;

namespace KungFood.Integration.Tests.Imports;

public class ImportingAPageFromTheBrowser
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private static byte[] CreatePage(string title) =>
        Encoding.UTF8.GetBytes(
            RecipePageHtml.BuildRecipePage(
                title,
                ["1 1/2 cups flour, sifted", "2 eggs"],
                ["Whisk.", "Fry."]
            )
        );

    [Test]
    public async Task A_page_the_browser_sent_is_kept_as_the_snapshot_and_drafted_without_the_server_fetching_it()
    {
        var sam = await App.CreateHouseholdAsync();
        var address = App.Pages.CreateUrl("pancakes");
        var title = $"Pancakes {ImportScenes.CreateUniqueWord()}";
        var html = CreatePage(title);

        var started = await App.Send<Result<Import>>(
            new StartPageImport(sam, address.AbsoluteUri, html)
        );
        var import = await ImportScenes.WaitUntilSettledAsync(App, sam, started.Value.Id);

        await Assert.That(started.Value.Kind).IsEqualTo(ImportSourceKind.Url);
        await Assert.That(started.Value.SourceUrl).IsEqualTo(address);
        await Assert.That(import.Status).IsEqualTo(ImportStatus.Drafted);
        var draft = import.Draft!;
        await Assert.That(draft.Title).IsEqualTo(title);
        await Assert
            .That(draft.IngredientGroups.Single().Lines.Select(line => line.Text))
            .IsEquivalentTo(["1 1/2 cups flour, sifted", "2 eggs"]);
        await Assert.That(draft.SourceUrl).IsEqualTo(address.AbsoluteUri);
        var snapshot = import.Snapshot!;
        await Assert.That(snapshot.FinalUrl).IsEqualTo(address);
        await Assert.That(snapshot.ContentType).IsEqualTo("text/html");
        await Assert.That(snapshot.Charset).IsEqualTo("utf-8");
        await Assert.That(snapshot.Size).IsEqualTo(html.Length);
        await Assert
            .That(snapshot.Sha256)
            .IsEqualTo(Convert.ToHexStringLower(SHA256.HashData(html)));
        var stored = await App.UsePortAsync<IBlobStore, Blob?>(blobs =>
            blobs.ReadAsync(sam.HouseholdId, snapshot.Blob)
        );
        await Assert.That(stored!.Content).IsEquivalentTo(html);
        await Assert.That(stored.ContentType).IsEqualTo("text/html; charset=utf-8");
        await Assert.That(App.Pages.CountPageRequests(address)).IsEqualTo(0);
    }

    [Test]
    public async Task The_part_of_the_address_after_the_hash_is_dropped()
    {
        var sam = await App.CreateHouseholdAsync();
        var address = App.Pages.CreateUrl("pancakes");

        var started = await App.Send<Result<Import>>(
            new StartPageImport(sam, $"{address.AbsoluteUri}#comments", CreatePage("Pancakes"))
        );

        await Assert.That(started.Value.SourceUrl).IsEqualTo(address);
        await Assert.That(started.Value.Snapshot!.FinalUrl).IsEqualTo(address);
    }

    [Test]
    [Arguments("")]
    [Arguments(" \r\n\t ")]
    public async Task A_blank_page_is_refused_and_nothing_is_recorded_or_stored(string html)
    {
        var sam = await App.CreateHouseholdAsync();

        var started = await App.Send<Result<Import>>(
            new StartPageImport(
                sam,
                App.Pages.CreateUrl().AbsoluteUri,
                Encoding.UTF8.GetBytes(html)
            )
        );

        await Assert.That(started.HasError<ImportPageInvalid>()).IsTrue();
        await AssertNothingKeptAsync(sam);
    }

    [Test]
    public async Task A_page_over_the_limit_is_refused_and_nothing_is_recorded_or_stored()
    {
        var sam = await App.CreateHouseholdAsync();
        var over = new byte[ImportRules.PageMaxBytes + 1];
        Array.Fill(over, (byte)'a');

        var started = await App.Send<Result<Import>>(
            new StartPageImport(sam, App.Pages.CreateUrl().AbsoluteUri, over)
        );

        await Assert.That(started.HasError<ImportPageTooLarge>()).IsTrue();
        await AssertNothingKeptAsync(sam);
    }

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("not an address")]
    [Arguments("ftp://recipes.example/pancakes")]
    public async Task An_address_that_cannot_be_imported_is_refused_and_nothing_is_recorded_or_stored(
        string? address
    )
    {
        var sam = await App.CreateHouseholdAsync();

        var started = await App.Send<Result<Import>>(
            new StartPageImport(sam, address, CreatePage("Pancakes"))
        );

        await Assert.That(started.HasError<ImportUrlInvalid>()).IsTrue();
        await AssertNothingKeptAsync(sam);
    }

    private async Task AssertNothingKeptAsync(KungFood.Domain.Households.Caller who)
    {
        await Assert.That(await App.Send<IReadOnlyList<Import>>(new ListImports(who))).IsEmpty();
        await Assert.That(App.Blobs.CountHeldBlobs(who.HouseholdId)).IsEqualTo(0);
    }
}
