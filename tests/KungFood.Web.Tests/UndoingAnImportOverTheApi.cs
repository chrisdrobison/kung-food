using KungFood.Contracts;
using KungFood.Domain.Blobs;
using KungFood.Domain.Households;
using KungFood.Domain.Imports;
using KungFood.Domain.Recipes;
using KungFood.Repositories;
using KungFood.Web.Auth;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Wolverine;
using LiveImportsController = KungFood.Web.Controllers.ImportsController;

namespace KungFood.Web.Tests;

// The real controller and handlers behind the API host, with recipes, imports and blobs held in memory.
public class UndoingAnImportOverTheApi
{
    private static readonly Guid Household = Guid.NewGuid();
    private static readonly Guid Account = Guid.NewGuid();
    private static readonly BlobId Snapshot = new(Guid.NewGuid());

    [Test]
    public async Task Undoing_a_saved_import_answers_the_import_as_undone_and_removes_the_recipe_and_the_page()
    {
        var (site, imports, recipes, blobs, importId, recipeId) = Saved(version: 1);
        using var _ = site;

        var undone = await Imports(site)
            .Undo(Household, importId, new ImportUndo(false), CancellationToken.None);

        var detail = ValueOf<ImportDetail>(undone);
        await Assert.That(StatusOf(undone)).IsEqualTo(StatusCodes.Status200OK);
        await Assert.That(detail.State).IsEqualTo(ImportState.Undone);
        await Assert.That(detail.UndoneAt).IsNotNull();
        await Assert.That(detail.RecipeId).IsNull();
        await Assert.That(detail.Snapshot).IsNull();
        await Assert.That(detail.Draft).IsNull();
        await Assert.That(detail.Url).IsEqualTo("https://recipes.example/pie");
        await Assert.That(await recipes.FindAsync(Household, recipeId)).IsNull();
        await Assert.That(blobs.Removed).IsEquivalentTo([(Household, Snapshot)]);
        var read = await Imports(site).Get(Household, importId, CancellationToken.None);
        await Assert.That(ValueOf<ImportDetail>(read).State).IsEqualTo(ImportState.Undone);
    }

    [Test]
    public async Task An_edited_recipe_is_a_409_with_the_edit_count_until_the_request_confirms_losing_them()
    {
        var (site, _, recipes, blobs, importId, recipeId) = Saved(version: 3);
        using var _ = site;

        var refused = await Imports(site)
            .Undo(Household, importId, new ImportUndo(false), CancellationToken.None);

        await Assert.That(StatusOf(refused)).IsEqualTo(StatusCodes.Status409Conflict);
        await Assert
            .That(ProblemOf(refused).Type)
            .IsEqualTo("urn:kungfood:problem:import-has-edits");
        await Assert.That(ProblemOf(refused).Extensions["edits"]).IsEqualTo(2);
        await Assert.That(await recipes.FindAsync(Household, recipeId)).IsNotNull();
        await Assert.That(blobs.Removed).IsEmpty();

        var confirmed = await Imports(site)
            .Undo(Household, importId, new ImportUndo(true), CancellationToken.None);

        await Assert.That(ValueOf<ImportDetail>(confirmed).State).IsEqualTo(ImportState.Undone);
        await Assert.That(await recipes.FindAsync(Household, recipeId)).IsNull();
    }

    [Test]
    public async Task A_second_undo_and_an_import_not_saved_are_a_409_not_saved_and_an_unknown_import_a_404()
    {
        var (site, imports, _, _, importId, _) = Saved(version: 1);
        using var _ = site;
        var controller = Imports(site);
        await controller.Undo(Household, importId, new ImportUndo(false), CancellationToken.None);
        var queued = Guid.NewGuid();
        await imports.AddAsync(
            Household,
            new Import(
                queued,
                new Uri("https://recipes.example/pie"),
                ImportStatus.Queued,
                Account,
                DateTimeOffset.UnixEpoch,
                null,
                null
            )
        );

        var again = await controller.Undo(
            Household,
            importId,
            new ImportUndo(true),
            CancellationToken.None
        );
        var notDone = await controller.Undo(
            Household,
            queued,
            new ImportUndo(true),
            CancellationToken.None
        );
        var unknown = await controller.Undo(
            Household,
            Guid.NewGuid(),
            new ImportUndo(true),
            CancellationToken.None
        );

        await Assert.That(StatusOf(again)).IsEqualTo(StatusCodes.Status409Conflict);
        await Assert.That(ProblemOf(again).Type).IsEqualTo("urn:kungfood:problem:import-not-saved");
        await Assert
            .That(ProblemOf(notDone).Type)
            .IsEqualTo("urn:kungfood:problem:import-not-saved");
        await Assert.That(StatusOf(unknown)).IsEqualTo(StatusCodes.Status404NotFound);
        await Assert.That(ProblemOf(unknown).Type).IsEqualTo("urn:kungfood:problem:no-such-import");
    }

    [Test]
    public async Task An_import_of_another_household_is_a_404_and_nothing_is_removed()
    {
        var (site, _, recipes, blobs, importId, recipeId) = Saved(version: 1);
        using var _ = site;
        var other = Imports(site, Guid.NewGuid());

        var refused = await other.Undo(
            Household,
            importId,
            new ImportUndo(true),
            CancellationToken.None
        );

        await Assert.That(StatusOf(refused)).IsEqualTo(StatusCodes.Status404NotFound);
        await Assert.That(ProblemOf(refused).Type).IsEqualTo("urn:kungfood:problem:no-such-import");
        await Assert.That(await recipes.FindAsync(Household, recipeId)).IsNotNull();
        await Assert.That(blobs.Removed).IsEmpty();
    }

    private static (
        WebApplicationFactory<Program> Site,
        InMemoryImports Imports,
        InMemoryRecipes Recipes,
        RemovedBlobs Blobs,
        Guid ImportId,
        Guid RecipeId
    ) Saved(int version)
    {
        var imports = new InMemoryImports();
        var recipes = new InMemoryRecipes();
        var blobs = new RemovedBlobs();
        var site = new BuiltSite().WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IRecipeRepository>();
                services.AddSingleton<IRecipeRepository>(recipes);
                services.RemoveAll<IImportRepository>();
                services.AddSingleton<IImportRepository>(imports);
                services.RemoveAll<IBlobStore>();
                services.AddSingleton<IBlobStore>(blobs);
            })
        );
        var importId = Guid.NewGuid();
        var recipeId = Guid.NewGuid();
        imports
            .AddAsync(
                Household,
                new Import(
                    importId,
                    new Uri("https://recipes.example/pie"),
                    ImportStatus.Saved,
                    Account,
                    DateTimeOffset.UnixEpoch,
                    null,
                    new PageSnapshot(
                        Snapshot,
                        new Uri("https://recipes.example/pie"),
                        DateTimeOffset.UnixEpoch,
                        "ab",
                        "text/html",
                        3
                    ),
                    null,
                    recipeId
                )
            )
            .GetAwaiter()
            .GetResult();
        recipes
            .AddAsync(
                Household,
                new Recipe(
                    recipeId,
                    "Pie",
                    [],
                    [],
                    DateTimeOffset.UnixEpoch,
                    DateTimeOffset.UnixEpoch,
                    version
                ),
                Account
            )
            .GetAwaiter()
            .GetResult();
        return (site, imports, recipes, blobs, importId, recipeId);
    }

    private static LiveImportsController Imports(
        WebApplicationFactory<Program> site,
        Guid? household = null
    )
    {
        var scope = site.Services.CreateScope();
        var http = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        http.Features.Set(new CallerFeature(new Caller(Account, household ?? Household)));
        return new LiveImportsController(http.RequestServices.GetRequiredService<IMessageBus>())
        {
            ControllerContext = new ControllerContext { HttpContext = http },
        };
    }

    private static T ValueOf<T>(ActionResult<T> result) =>
        result.Value ?? (T)((ObjectResult)result.Result!).Value!;

    private static ProblemDetails ProblemOf<T>(ActionResult<T> result) =>
        (ProblemDetails)((ObjectResult)result.Result!).Value!;

    private static int StatusOf<T>(ActionResult<T> result) =>
        ((ObjectResult)result.Result!).StatusCode ?? StatusCodes.Status200OK;
}
