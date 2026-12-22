using System.Diagnostics;
using FluentResults;
using KungFood.Application.Imports;
using KungFood.Domain.Imports;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.Imports;

public class AwaitingAnImport
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task A_page_still_being_fetched_is_returned_queued_when_the_wait_ends_and_is_not_held_longer()
    {
        var sam = await App.CreateHouseholdAsync();
        var url = App.Pages.CreateUrl();
        App.Pages.ServeHtml(url, ImportScenes.CreatePancakesHtml());
        var release = App.Pages.Hold(url);
        var started = await ImportScenes.StartImportAsync(App, sam, url);

        var timer = Stopwatch.StartNew();
        var waited = await App.Send<Result<Import>>(
            new AwaitImport(sam, started.Id, TimeSpan.FromSeconds(1))
        );
        timer.Stop();
        release();

        await Assert.That(waited.Value.Status).IsEqualTo(ImportStatus.Queued);
        await Assert.That(timer.Elapsed).IsGreaterThanOrEqualTo(TimeSpan.FromMilliseconds(900));
        await Assert.That(timer.Elapsed).IsLessThan(TimeSpan.FromSeconds(10));
    }

    [Test]
    public async Task A_page_fetched_and_read_while_waiting_is_returned_drafted_before_the_wait_ends()
    {
        var sam = await App.CreateHouseholdAsync();
        var url = App.Pages.CreateUrl();
        App.Pages.ServeHtml(url, ImportScenes.CreatePancakesHtml());
        var release = App.Pages.Hold(url);
        var started = await ImportScenes.StartImportAsync(App, sam, url);

        var waiting = App.Send<Result<Import>>(
            new AwaitImport(sam, started.Id, TimeSpan.FromMinutes(5))
        );
        release();
        var waited = await waiting.WaitAsync(TimeSpan.FromSeconds(60));

        await Assert.That(waited.Value.Status).IsEqualTo(ImportStatus.Drafted);
        await Assert.That(waited.Value.Draft!.Title).IsEqualTo("Buttermilk Pancakes");
    }

    [Test]
    public async Task An_import_that_is_already_drafted_is_returned_at_once()
    {
        var sam = await App.CreateHouseholdAsync();
        var started = await App.Send<Result<Import>>(
            new StartImport(
                sam,
                null,
                "Toast\n\nIngredients\n2 slices bread\n\nMethod\n1. Toast it."
            )
        );
        await ImportScenes.WaitUntilSettledAsync(App, sam, started.Value.Id);

        var timer = Stopwatch.StartNew();
        var waited = await App.Send<Result<Import>>(
            new AwaitImport(sam, started.Value.Id, TimeSpan.FromMinutes(5))
        );

        await Assert.That(waited.Value.Status).IsEqualTo(ImportStatus.Drafted);
        await Assert.That(timer.Elapsed).IsLessThan(TimeSpan.FromSeconds(10));
    }

    [Test]
    public async Task Another_households_import_is_no_such_import()
    {
        var sam = await App.CreateHouseholdAsync();
        var stranger = await App.CreateHouseholdAsync();
        var started = await App.Send<Result<Import>>(
            new StartImport(
                sam,
                null,
                "Toast\n\nIngredients\n2 slices bread\n\nMethod\n1. Toast it."
            )
        );

        var waited = await App.Send<Result<Import>>(
            new AwaitImport(stranger, started.Value.Id, TimeSpan.FromSeconds(1))
        );

        await Assert.That(waited.IsFailed).IsTrue();
        await Assert.That(waited.Errors[0]).IsTypeOf<NoSuchImport>();
    }
}
