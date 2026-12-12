using System.Text;
using System.Text.Json;
using KungFood.Contracts;
using KungFood.Domain.Blobs;
using KungFood.Domain.Households;
using KungFood.Domain.Imports;
using KungFood.Repositories;
using KungFood.Testing;
using KungFood.Web.Auth;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Wolverine;
using LiveImportsController = KungFood.Web.Controllers.ImportsController;

namespace KungFood.Web.Tests;

// The real controller and handlers behind the API host, with imports and blobs held in memory.
public class ChoosingRecipesOverTheApi
{
    private static readonly Guid Household = Guid.NewGuid();
    private static readonly Guid Account = Guid.NewGuid();

    private static string Recipe(string title) =>
        $"{title}\nIngredients\n2 cups flour\n1 tbsp salt\n3 eggs\n4 pears\nMethod\n1. Mix.\n2. Bake.";

    private static readonly string Cookbook =
        $"{Recipe("Lentil Soup")}\n{Recipe("Pear Tart")}\n{Recipe("Beet Salad")}";

    private sealed record Seed(
        WebApplicationFactory<Program> Site,
        InMemoryImportRepository Imports,
        InMemoryBlobStore Blobs,
        Guid Waiting
    );

    private static Domain.Imports.Import Import(
        ImportStatus status,
        BlobId? blob = null,
        DateTimeOffset? at = null,
        Guid? parent = null,
        int? index = null,
        string? title = null
    ) =>
        new(
            Guid.NewGuid(),
            null,
            status,
            Account,
            at ?? DateTimeOffset.UnixEpoch,
            null,
            blob is { } kept
                ? new PageSnapshot(
                    kept,
                    null,
                    DateTimeOffset.UnixEpoch,
                    "ab",
                    "text/plain",
                    10,
                    "utf-8"
                )
                : null,
            Kind: Domain.Imports.ImportSourceKind.Text,
            ParentId: parent,
            PartIndex: index,
            PartTitle: title
        );

    private static async Task<Seed> SeededAsync(RemovedBlobs? removed = null)
    {
        var imports = new InMemoryImportRepository();
        var blobs = new InMemoryBlobStore();
        var site = new BuiltSite().WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IImportRepository>();
                services.AddSingleton<IImportRepository>(imports);
                services.RemoveAll<IBlobStore>();
                services.AddSingleton<IBlobStore>(
                    removed is null ? blobs : new Forwarding(blobs, removed)
                );
            })
        );
        var kept = await blobs.StoreAsync(
            Household,
            new Blob(Encoding.UTF8.GetBytes(Cookbook), "text/plain; charset=utf-8")
        );
        var waiting = Import(ImportStatus.NeedsChoice, kept, DateTimeOffset.UnixEpoch.AddHours(1));
        await imports.AddAsync(Household, waiting);
        return new Seed(site, imports, blobs, waiting.Id);
    }

    [Test]
    public async Task Reading_an_import_that_waits_gives_the_recipes_found_and_none_of_the_text()
    {
        var seed = await SeededAsync();
        using var _ = seed.Site;

        var read = await Imports(seed.Site).Get(Household, seed.Waiting, CancellationToken.None);

        var detail = (ImportDetail)((OkObjectResult)read.Result!).Value!;
        await Assert.That(detail.State).IsEqualTo(ImportState.NeedsChoice);
        await Assert
            .That(detail.Found!.Select(f => f.Title))
            .IsEquivalentTo(["Lentil Soup", "Pear Tart", "Beet Salad"]);
        await Assert.That(detail.Found![0].IngredientLines).IsEqualTo(4);
        await Assert.That(detail.Found![0].Steps).IsEqualTo(2);
        await Assert
            .That(detail.Found![0].Preview)
            .IsEquivalentTo(["2 cups flour", "1 tbsp salt", "3 eggs"]);
        await Assert.That(detail.Children).IsEmpty();
        await Assert.That(detail.Text).IsNull();
    }

    [Test]
    public async Task An_import_that_is_not_waiting_leaves_the_new_properties_off_the_wire()
    {
        var seed = await SeededAsync();
        using var _ = seed.Site;
        var failed = Import(ImportStatus.Failed);
        await seed.Imports.AddAsync(Household, failed);

        var read = await Imports(seed.Site).Get(Household, failed.Id, CancellationToken.None);

        var options = seed
            .Site.Services.GetRequiredService<IOptions<Microsoft.AspNetCore.Mvc.JsonOptions>>()
            .Value.JsonSerializerOptions;
        var json = JsonSerializer.Serialize(((OkObjectResult)read.Result!).Value, options);
        foreach (var name in new[] { "found", "children", "parentId", "partIndex" })
            await Assert.That(json).DoesNotContain($"\"{name}\"");
    }

    [Test]
    public async Task Choosing_is_a_202_with_an_import_for_each_in_the_order_asked_and_a_second_choice_answers_the_same_import()
    {
        var seed = await SeededAsync();
        using var _ = seed.Site;
        var controller = Imports(seed.Site);

        var chosen = await controller.Choose(
            Household,
            seed.Waiting,
            new NewImportChoice([2, 0]),
            CancellationToken.None
        );
        var again = await controller.Choose(
            Household,
            seed.Waiting,
            new NewImportChoice([0]),
            CancellationToken.None
        );

        var details = (IReadOnlyList<ImportDetail>)((AcceptedResult)chosen.Result!).Value!;
        await Assert.That(details.Select(d => d.PartIndex!.Value)).IsEquivalentTo([2, 0]);
        await Assert.That(details.All(d => d.ParentId == seed.Waiting)).IsTrue();
        await Assert.That(details.All(d => d.Kind == Contracts.ImportSourceKind.Text)).IsTrue();
        var repeated = (IReadOnlyList<ImportDetail>)((AcceptedResult)again.Result!).Value!;
        await Assert.That(repeated.Single().Id).IsEqualTo(details[1].Id);
        var read = await controller.Get(Household, seed.Waiting, CancellationToken.None);
        var waiting = (ImportDetail)((OkObjectResult)read.Result!).Value!;
        await Assert.That(waiting.Children!.Select(c => c.PartIndex!.Value)).IsEquivalentTo([0, 2]);
        await Assert.That(waiting.Children!.All(c => c.ParentId == seed.Waiting)).IsTrue();
    }

    [Test]
    public async Task Importing_it_all_as_one_recipe_is_a_202_with_one_import_at_place_minus_one_and_the_same_one_again()
    {
        var seed = await SeededAsync();
        using var _ = seed.Site;
        var controller = Imports(seed.Site);

        var whole = await controller.Choose(
            Household,
            seed.Waiting,
            new NewImportChoice(null, true),
            CancellationToken.None
        );
        var again = await controller.Choose(
            Household,
            seed.Waiting,
            new NewImportChoice([], true),
            CancellationToken.None
        );
        var mixed = await controller.Choose(
            Household,
            seed.Waiting,
            new NewImportChoice([0], true),
            CancellationToken.None
        );

        var first = ((IReadOnlyList<ImportDetail>)((AcceptedResult)whole.Result!).Value!).Single();
        var second = ((IReadOnlyList<ImportDetail>)((AcceptedResult)again.Result!).Value!).Single();
        await Assert.That(first.PartIndex).IsEqualTo(-1);
        await Assert.That(first.ParentId).IsEqualTo(seed.Waiting);
        await Assert.That(second.Id).IsEqualTo(first.Id);
        await Assert.That(StatusOf(mixed.Result!)).IsEqualTo(StatusCodes.Status400BadRequest);
        await Assert
            .That(ProblemOf(mixed.Result!).Type)
            .IsEqualTo("urn:kungfood:problem:import-choice-invalid");
    }

    [Test]
    public async Task A_choice_that_is_empty_repeats_or_is_out_of_range_is_a_400_import_choice_invalid()
    {
        var seed = await SeededAsync();
        using var _ = seed.Site;

        foreach (var indexes in new[] { Array.Empty<int>(), [1, 1], [3], [-1] })
        {
            var refused = await Imports(seed.Site)
                .Choose(
                    Household,
                    seed.Waiting,
                    new NewImportChoice(indexes),
                    CancellationToken.None
                );

            await Assert.That(StatusOf(refused.Result!)).IsEqualTo(StatusCodes.Status400BadRequest);
            await Assert
                .That(ProblemOf(refused.Result!).Type)
                .IsEqualTo("urn:kungfood:problem:import-choice-invalid");
        }
    }

    [Test]
    public async Task Choosing_from_an_import_that_is_not_waiting_is_a_409_and_from_an_unknown_or_other_households_import_a_404()
    {
        var seed = await SeededAsync();
        using var _ = seed.Site;
        var failed = Import(ImportStatus.Failed);
        await seed.Imports.AddAsync(Household, failed);

        var notWaiting = await Imports(seed.Site)
            .Choose(Household, failed.Id, new NewImportChoice([0]), CancellationToken.None);
        var unknown = await Imports(seed.Site)
            .Choose(Household, Guid.NewGuid(), new NewImportChoice([0]), CancellationToken.None);
        var other = await Imports(seed.Site, Guid.NewGuid())
            .Choose(Household, seed.Waiting, new NewImportChoice([0]), CancellationToken.None);

        await Assert.That(StatusOf(notWaiting.Result!)).IsEqualTo(StatusCodes.Status409Conflict);
        await Assert
            .That(ProblemOf(notWaiting.Result!).Type)
            .IsEqualTo("urn:kungfood:problem:import-has-no-choice");
        foreach (var refused in new[] { unknown, other })
        {
            await Assert.That(StatusOf(refused.Result!)).IsEqualTo(StatusCodes.Status404NotFound);
            await Assert
                .That(ProblemOf(refused.Result!).Type)
                .IsEqualTo("urn:kungfood:problem:no-such-import");
        }
        await Assert.That(seed.Imports.Count).IsEqualTo(2);
    }

    [Test]
    public async Task The_queue_is_a_200_of_the_households_unfinished_imports_newest_first_with_their_names()
    {
        var seed = await SeededAsync();
        using var _ = seed.Site;
        var child = Import(
            ImportStatus.Fetched,
            at: DateTimeOffset.UnixEpoch.AddHours(2),
            parent: seed.Waiting,
            index: 1,
            title: "Pear Tart"
        );
        await seed.Imports.AddAsync(Household, child);
        await seed.Imports.AddAsync(
            Household,
            Import(ImportStatus.Saved, at: DateTimeOffset.UnixEpoch.AddHours(3))
        );
        await seed.Imports.AddAsync(
            Household,
            Import(ImportStatus.Discarded, at: DateTimeOffset.UnixEpoch.AddHours(4))
        );
        await seed.Imports.AddAsync(
            Guid.NewGuid(),
            Import(ImportStatus.Failed, at: DateTimeOffset.UnixEpoch.AddHours(5))
        );

        var listed = await Imports(seed.Site).List(Household, CancellationToken.None);

        var items = (IReadOnlyList<ImportListItem>)((OkObjectResult)listed.Result!).Value!;
        await Assert.That(items.Select(i => i.Id).SequenceEqual([child.Id, seed.Waiting])).IsTrue();
        await Assert.That(items[0].Name).IsEqualTo("Pear Tart");
        await Assert.That(items[0].ParentId).IsEqualTo(seed.Waiting);
        await Assert.That(items[0].State).IsEqualTo(ImportState.Fetched);
        await Assert.That(items[1].Name).IsEqualTo("Pasted text");
        await Assert.That(items[1].State).IsEqualTo(ImportState.NeedsChoice);
    }

    [Test]
    public async Task Discarding_is_a_204_that_removes_the_stored_text_and_leaves_the_queue()
    {
        var removed = new RemovedBlobs();
        var seed = await SeededAsync(removed);
        using var _ = seed.Site;
        var snapshot = (await seed.Imports.FindAsync(Household, seed.Waiting))!.Snapshot!;

        var discarded = await Imports(seed.Site)
            .Discard(Household, seed.Waiting, CancellationToken.None);
        var listed = await Imports(seed.Site).List(Household, CancellationToken.None);

        await Assert.That(discarded).IsTypeOf<NoContentResult>();
        await Assert.That(removed.Removed).IsEquivalentTo([(Household, snapshot.Blob)]);
        await Assert
            .That((IReadOnlyList<ImportListItem>)((OkObjectResult)listed.Result!).Value!)
            .IsEmpty();
    }

    [Test]
    public async Task Discarding_a_saved_import_is_a_409_import_already_saved_and_one_discarded_twice_a_409_not_discardable()
    {
        var removed = new RemovedBlobs();
        var seed = await SeededAsync(removed);
        using var _ = seed.Site;
        var saved = Import(ImportStatus.Saved);
        await seed.Imports.AddAsync(Household, saved);
        var controller = Imports(seed.Site);
        await controller.Discard(Household, seed.Waiting, CancellationToken.None);

        var savedRefused = await controller.Discard(Household, saved.Id, CancellationToken.None);
        var twice = await controller.Discard(Household, seed.Waiting, CancellationToken.None);

        await Assert.That(StatusOf(savedRefused)).IsEqualTo(StatusCodes.Status409Conflict);
        await Assert
            .That(ProblemOf(savedRefused).Type)
            .IsEqualTo("urn:kungfood:problem:import-already-saved");
        await Assert.That(StatusOf(twice)).IsEqualTo(StatusCodes.Status409Conflict);
        await Assert
            .That(ProblemOf(twice).Type)
            .IsEqualTo("urn:kungfood:problem:import-not-discardable");
        await Assert.That(removed.Removed.Count).IsEqualTo(1);
    }

    [Test]
    public async Task Discarding_an_unknown_or_other_households_import_is_a_404_and_removes_nothing()
    {
        var removed = new RemovedBlobs();
        var seed = await SeededAsync(removed);
        using var _ = seed.Site;

        var unknown = await Imports(seed.Site)
            .Discard(Household, Guid.NewGuid(), CancellationToken.None);
        var other = await Imports(seed.Site, Guid.NewGuid())
            .Discard(Household, seed.Waiting, CancellationToken.None);

        foreach (var refused in new[] { unknown, other })
        {
            await Assert.That(StatusOf(refused)).IsEqualTo(StatusCodes.Status404NotFound);
            await Assert
                .That(ProblemOf(refused).Type)
                .IsEqualTo("urn:kungfood:problem:no-such-import");
        }
        await Assert.That(removed.Removed).IsEmpty();
        await Assert
            .That((await seed.Imports.FindAsync(Household, seed.Waiting))!.Status)
            .IsEqualTo(ImportStatus.NeedsChoice);
    }

    private static LiveImportsController Imports(
        WebApplicationFactory<Program> site,
        Guid? household = null
    )
    {
        var http = new DefaultHttpContext
        {
            RequestServices = site.Services.CreateScope().ServiceProvider,
        };
        http.Features.Set(new CallerFeature(new Caller(Account, household ?? Household)));
        return new LiveImportsController(http.RequestServices.GetRequiredService<IMessageBus>())
        {
            ControllerContext = new ControllerContext { HttpContext = http },
        };
    }

    private static ProblemDetails ProblemOf(IActionResult result) =>
        (ProblemDetails)((ObjectResult)result).Value!;

    private static int StatusOf(IActionResult result) =>
        ((ObjectResult)result).StatusCode ?? StatusCodes.Status200OK;

    // Stores and reads in the first store, and reports each removal to the second.
    private sealed class Forwarding(IBlobStore inner, RemovedBlobs removed) : IBlobStore
    {
        public Task<BlobId> StoreAsync(
            Guid householdId,
            Blob blob,
            CancellationToken cancellationToken = default
        ) => inner.StoreAsync(householdId, blob, cancellationToken);

        public Task<Blob?> ReadAsync(
            Guid householdId,
            BlobId id,
            CancellationToken cancellationToken = default
        ) => inner.ReadAsync(householdId, id, cancellationToken);

        public Task<bool> RemoveAsync(
            Guid householdId,
            BlobId id,
            CancellationToken cancellationToken = default
        ) => removed.RemoveAsync(householdId, id, cancellationToken);
    }
}
