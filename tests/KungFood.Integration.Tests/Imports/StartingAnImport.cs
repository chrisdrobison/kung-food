using System.Security.Cryptography;
using FluentResults;
using KungFood.Application.Imports;
using KungFood.Domain.Blobs;
using KungFood.Domain.Imports;
using KungFood.Integration.Tests.UseCases;
using KungFood.Repositories;

namespace KungFood.Integration.Tests.Imports;

public class StartingAnImport
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private static readonly DateTimeOffset Afternoon = new(2026, 12, 9, 14, 30, 0, TimeSpan.Zero);

    [Test]
    public async Task A_member_starts_an_import_that_is_recorded_as_queued_for_the_household_and_can_be_read()
    {
        App.Clock.Set(Afternoon);
        var sam = await App.CreateHouseholdAsync();
        var url = App.Pages.CreateUrl();
        App.Pages.ServeHtml(url, ImportScenes.CreatePancakesHtml());
        var release = App.Pages.Hold(url);

        var started = await App.Send<Result<Import>>(new StartImport(sam, url.AbsoluteUri));
        var read = await App.Send<Result<Import>>(new GetImport(sam, started.Value.Id));
        release();

        await Assert.That(started.IsSuccess).IsTrue();
        await Assert.That(started.Value.Status).IsEqualTo(ImportStatus.Queued);
        await Assert.That(started.Value.SourceUrl).IsEqualTo(url);
        await Assert.That(started.Value.StartedBy).IsEqualTo(sam.AccountId);
        await Assert.That(started.Value.StartedAt).IsEqualTo(App.Clock.GetUtcNow());
        await Assert.That(read.Value.Status).IsEqualTo(ImportStatus.Queued);
    }

    [Test]
    public async Task The_fetch_runs_after_the_request_and_keeps_the_page_with_its_address_time_and_hash()
    {
        var sam = await App.CreateHouseholdAsync();
        var url = App.Pages.CreateUrl();
        var final = new Uri($"https://www.recipes.example/{Guid.NewGuid():N}/pancakes");
        var page = new FetchedPage(
            System.Text.Encoding.UTF8.GetBytes(ImportScenes.CreatePancakesHtml()),
            final,
            "text/html"
        );
        App.Pages.Serve(url, page);
        var release = App.Pages.Hold(url);

        var started = await ImportScenes.StartImportAsync(App, sam, url);
        var whileWaiting = await App.Send<Result<Import>>(new GetImport(sam, started.Id));
        release();
        var settled = await ImportScenes.WaitUntilSettledAsync(App, sam, started.Id);

        await Assert.That(whileWaiting.Value.Status).IsEqualTo(ImportStatus.Queued);
        await Assert.That(settled.Status).IsEqualTo(ImportStatus.Drafted);
        await Assert.That(settled.Failure).IsNull();
        var snapshot = settled.Snapshot!;
        await Assert.That(snapshot.FinalUrl).IsEqualTo(final);
        // The fetch is a cascaded step, outside the test's clock, so only that it has a time is asserted.
        await Assert.That(snapshot.FetchedAt).IsNotEqualTo(default(DateTimeOffset));
        await Assert
            .That(snapshot.Sha256)
            .IsEqualTo(Convert.ToHexStringLower(SHA256.HashData(page.Content)));
        await Assert.That(snapshot.ContentType).IsEqualTo("text/html");
        await Assert.That(snapshot.Size).IsEqualTo(page.Content.Length);
        var stored = await App.UsePortAsync<IBlobStore, Blob?>(blobs =>
            blobs.ReadAsync(sam.HouseholdId, snapshot.Blob)
        );
        await Assert.That(stored!.Content).IsEquivalentTo(page.Content);
    }

    [Test]
    [Arguments(ImportFailure.BlockedAddress)]
    [Arguments(ImportFailure.TooLarge)]
    [Arguments(ImportFailure.NotAWebPage)]
    [Arguments(ImportFailure.TimedOut)]
    [Arguments(ImportFailure.Unreachable)]
    [Arguments(ImportFailure.BadStatus)]
    public async Task A_page_that_cannot_be_fetched_fails_the_import_with_that_reason_and_stores_nothing(
        ImportFailure failure
    )
    {
        var sam = await App.CreateHouseholdAsync();
        var url = App.Pages.CreateUrl();
        App.Pages.Refuse(url, failure);

        var started = await ImportScenes.StartImportAsync(App, sam, url);
        var settled = await ImportScenes.WaitUntilSettledAsync(App, sam, started.Id);

        await Assert.That(settled.Status).IsEqualTo(ImportStatus.Failed);
        await Assert.That(settled.Failure).IsEqualTo(failure);
        await Assert.That(settled.Snapshot).IsNull();
        await Assert.That(App.Blobs.CountHeldBlobs(sam.HouseholdId)).IsEqualTo(0);
    }

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("   ")]
    [Arguments("pancakes")]
    [Arguments("/pancakes")]
    [Arguments("ftp://recipes.example/pancakes")]
    [Arguments("file:///etc/passwd")]
    [Arguments("javascript:alert(1)")]
    [Arguments("https://user:secret@recipes.example/pancakes")]
    public async Task An_address_that_is_not_an_absolute_http_or_https_address_with_no_user_info_is_refused_and_nothing_is_recorded_or_fetched(
        string? url
    )
    {
        var sam = await App.CreateHouseholdAsync();

        var started = await App.Send<Result<Import>>(new StartImport(sam, url));

        await Assert.That(started.HasError<ImportUrlInvalid>()).IsTrue();
        if (url is not null && Uri.TryCreate(url, UriKind.Absolute, out var address))
            await Assert.That(App.Pages.CountPageRequests(address)).IsEqualTo(0);
        await Assert.That(await App.Send<IReadOnlyList<Import>>(new ListImports(sam))).IsEmpty();
        await Assert.That(App.Blobs.CountHeldBlobs(sam.HouseholdId)).IsEqualTo(0);
    }

    [Test]
    public async Task Fetching_the_same_import_twice_fetches_and_stores_the_page_once()
    {
        var sam = await App.CreateHouseholdAsync();
        var url = App.Pages.CreateUrl();
        App.Pages.ServeHtml(url, ImportScenes.CreatePancakesHtml());
        var started = await ImportScenes.StartImportAsync(App, sam, url);
        await ImportScenes.WaitUntilSettledAsync(App, sam, started.Id);

        await App.Send(new FetchImport(sam, started.Id));

        await Assert.That(App.Pages.CountPageRequests(url)).IsEqualTo(1);
        await Assert.That(App.Blobs.CountHeldBlobs(sam.HouseholdId)).IsEqualTo(1);
    }

    [Test]
    public async Task Fetching_an_import_that_does_not_exist_fetches_nothing()
    {
        var sam = await App.CreateHouseholdAsync();

        await App.Send(new FetchImport(sam, Guid.NewGuid()));

        await Assert.That(App.Blobs.CountHeldBlobs(sam.HouseholdId)).IsEqualTo(0);
        await Assert.That(await App.Send<IReadOnlyList<Import>>(new ListImports(sam))).IsEmpty();
    }

    [Test]
    public async Task A_member_of_another_household_cannot_read_the_import_or_make_it_fetch()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        var url = App.Pages.CreateUrl();
        App.Pages.ServeHtml(url, ImportScenes.CreatePancakesHtml());
        var release = App.Pages.Hold(url);
        var started = await ImportScenes.StartImportAsync(App, sam, url);

        var alexReads = await App.Send<Result<Import>>(new GetImport(alex, started.Id));
        await App.Send(new FetchImport(alex, started.Id));
        var missing = await App.Send<Result<Import>>(new GetImport(alex, Guid.NewGuid()));
        var samReads = await App.Send<Result<Import>>(new GetImport(sam, started.Id));
        release();

        await Assert.That(alexReads.HasError<NoSuchImport>()).IsTrue();
        await Assert.That(missing.HasError<NoSuchImport>()).IsTrue();
        await Assert
            .That(alexReads.Errors.Single().Message)
            .IsEqualTo(missing.Errors.Single().Message);
        await Assert.That(samReads.Value.Status).IsEqualTo(ImportStatus.Queued);
    }
}
