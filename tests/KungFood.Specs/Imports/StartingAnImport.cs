using System.Security.Cryptography;
using FluentResults;
using KungFood.Application.Imports;
using KungFood.Domain.Imports;
using KungFood.Specs.Eaters;
using KungFood.Testing;

namespace KungFood.Specs.Imports;

public class StartingAnImport
{
    [Test]
    public async Task A_member_starts_an_import_that_is_recorded_as_queued_for_the_household_and_can_be_read()
    {
        await using var system = await ImportsSystem.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var release = system.Fake<FakePageFetcher>().Hold();

        var started = await system.Send<Result<Import>>(
            new StartImport(sam.Caller, ImportsSystem.Page.AbsoluteUri)
        );
        var read = await system.Send<Result<Import>>(new GetImport(sam.Caller, started.Value.Id));
        release();

        await Assert.That(started.IsSuccess).IsTrue();
        await Assert.That(started.Value.Status).IsEqualTo(ImportStatus.Queued);
        await Assert.That(started.Value.SourceUrl).IsEqualTo(ImportsSystem.Page);
        await Assert.That(started.Value.StartedBy).IsEqualTo(sam.AccountId);
        await Assert.That(started.Value.StartedAt).IsEqualTo(system.Fake<FakeClock>().GetUtcNow());
        await Assert.That(read.Value.Status).IsEqualTo(ImportStatus.Queued);
    }

    [Test]
    public async Task The_fetch_runs_after_the_request_and_keeps_the_page_with_its_address_time_and_hash()
    {
        await using var system = await ImportsSystem.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var final = new Uri("https://www.recipes.example/pancakes");
        var page = ImportsSystem.PageOf("<html><body>Pancakes</body></html>", final);
        system.Fake<FakePageFetcher>().Serve(ImportsSystem.Page, page);
        system.Fake<FakeRecipePageReader>().Serve(final, ImportsSystem.Pancakes());
        var release = system.Fake<FakePageFetcher>().Hold();

        var started = await ImportsSystem.StartedAsync(system, sam.Caller, ImportsSystem.Page);
        var whileWaiting = await system.Send<Result<Import>>(new GetImport(sam.Caller, started.Id));
        system.Fake<FakeClock>().Advance(TimeSpan.FromMinutes(1));
        release();
        var settled = await ImportsSystem.SettledAsync(system, sam.Caller, started.Id);

        await Assert.That(whileWaiting.Value.Status).IsEqualTo(ImportStatus.Queued);
        await Assert.That(settled.Status).IsEqualTo(ImportStatus.Drafted);
        await Assert.That(settled.Failure).IsNull();
        var snapshot = settled.Snapshot!;
        await Assert.That(snapshot.FinalUrl).IsEqualTo(final);
        await Assert.That(snapshot.FetchedAt).IsEqualTo(system.Fake<FakeClock>().GetUtcNow());
        await Assert
            .That(snapshot.Sha256)
            .IsEqualTo(Convert.ToHexStringLower(SHA256.HashData(page.Content)));
        await Assert.That(snapshot.ContentType).IsEqualTo("text/html");
        await Assert.That(snapshot.Size).IsEqualTo(page.Content.Length);
        var stored = await system
            .Fake<InMemoryBlobStore>()
            .ReadAsync(sam.Caller.HouseholdId, snapshot.Blob);
        await Assert.That(stored!.Content).IsEquivalentTo(page.Content);
    }

    [Test]
    [Arguments(ImportFailure.BlockedAddress)]
    [Arguments(ImportFailure.NotAllowedByRobots)]
    [Arguments(ImportFailure.TooLarge)]
    [Arguments(ImportFailure.NotAWebPage)]
    [Arguments(ImportFailure.TimedOut)]
    [Arguments(ImportFailure.Unreachable)]
    [Arguments(ImportFailure.BadStatus)]
    public async Task A_page_that_cannot_be_fetched_fails_the_import_with_that_reason_and_stores_nothing(
        ImportFailure failure
    )
    {
        await using var system = await ImportsSystem.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        system.Fake<FakePageFetcher>().Refuse(ImportsSystem.Page, failure);

        var started = await ImportsSystem.StartedAsync(system, sam.Caller, ImportsSystem.Page);
        var settled = await ImportsSystem.SettledAsync(system, sam.Caller, started.Id);

        await Assert.That(settled.Status).IsEqualTo(ImportStatus.Failed);
        await Assert.That(settled.Failure).IsEqualTo(failure);
        await Assert.That(settled.Snapshot).IsNull();
        await Assert.That(system.Fake<InMemoryBlobStore>().Count).IsEqualTo(0);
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
        await using var system = await ImportsSystem.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");

        var started = await system.Send<Result<Import>>(new StartImport(sam.Caller, url));

        await Assert.That(started.HasError<ImportUrlInvalid>()).IsTrue();
        await Assert.That(system.Fake<FakePageFetcher>().Requested).IsEmpty();
        await Assert.That(system.Fake<InMemoryImportRepository>().Count).IsEqualTo(0);
    }

    [Test]
    public async Task Fetching_the_same_import_twice_fetches_and_stores_the_page_once()
    {
        await using var system = await ImportsSystem.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        system
            .Fake<FakePageFetcher>()
            .Serve(ImportsSystem.Page, ImportsSystem.PageOf("<html>Pancakes</html>"));
        var started = await ImportsSystem.StartedAsync(system, sam.Caller, ImportsSystem.Page);
        await ImportsSystem.SettledAsync(system, sam.Caller, started.Id);

        await system.Send(new FetchImport(sam.Caller, started.Id));

        await Assert.That(system.Fake<FakePageFetcher>().Requested.Count).IsEqualTo(1);
        await Assert.That(system.Fake<InMemoryBlobStore>().Count).IsEqualTo(1);
    }

    [Test]
    public async Task Fetching_an_import_that_does_not_exist_fetches_nothing()
    {
        await using var system = await ImportsSystem.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");

        await system.Send(new FetchImport(sam.Caller, Guid.NewGuid()));

        await Assert.That(system.Fake<FakePageFetcher>().Requested).IsEmpty();
        await Assert.That(system.Fake<InMemoryBlobStore>().Count).IsEqualTo(0);
    }

    [Test]
    public async Task A_member_of_another_household_cannot_read_the_import_or_make_it_fetch()
    {
        await using var system = await ImportsSystem.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");
        var release = system.Fake<FakePageFetcher>().Hold();
        var started = await ImportsSystem.StartedAsync(system, sam.Caller, ImportsSystem.Page);

        var alexReads = await system.Send<Result<Import>>(new GetImport(alex.Caller, started.Id));
        await system.Send(new FetchImport(alex.Caller, started.Id));
        var missing = await system.Send<Result<Import>>(new GetImport(alex.Caller, Guid.NewGuid()));
        var samReads = await system.Send<Result<Import>>(new GetImport(sam.Caller, started.Id));
        release();

        await Assert.That(alexReads.HasError<NoSuchImport>()).IsTrue();
        await Assert.That(missing.HasError<NoSuchImport>()).IsTrue();
        await Assert
            .That(alexReads.Errors.Single().Message)
            .IsEqualTo(missing.Errors.Single().Message);
        await Assert.That(samReads.Value.Status).IsEqualTo(ImportStatus.Queued);
    }
}
