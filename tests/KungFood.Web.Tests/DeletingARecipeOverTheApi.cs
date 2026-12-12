using KungFood.Contracts;
using KungFood.Domain.Blobs;
using KungFood.Domain.Households;
using KungFood.Domain.Imports;
using KungFood.Domain.Recipes;
using KungFood.Repositories;
using KungFood.Testing;
using KungFood.Web.Auth;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Wolverine;
using LiveImportsController = KungFood.Web.Controllers.ImportsController;
using LiveRecipesController = KungFood.Web.Controllers.RecipesController;

namespace KungFood.Web.Tests;

// The real controllers and handlers behind the API host, with recipes, imports and blobs held in memory.
public class DeletingARecipeOverTheApi
{
    private static readonly Guid Household = Guid.NewGuid();
    private static readonly Guid Account = Guid.NewGuid();
    private static readonly BlobId Snapshot = new(Guid.NewGuid());

    [Test]
    public async Task Deleting_an_imported_recipe_is_a_204_and_removes_the_recipe_and_the_page_and_the_import_says_so()
    {
        var (site, _, recipes, blobs, importId, recipeId) = Saved(version: 3);
        using var _ = site;

        var deleted = await Recipes(site).Delete(Household, recipeId, CancellationToken.None);

        await Assert.That(deleted).IsTypeOf<NoContentResult>();
        await Assert.That(await recipes.FindAsync(Household, recipeId)).IsNull();
        await Assert.That(blobs.Removed).IsEquivalentTo([(Household, Snapshot)]);
        var read = await Imports(site).Get(Household, importId, CancellationToken.None);
        var detail = (ImportDetail)((ObjectResult)read.Result!).Value!;
        await Assert.That(detail.State).IsEqualTo(ImportState.RecipeDeleted);
        await Assert.That(detail.RecipeDeletedAt).IsNotNull();
        await Assert.That(detail.RecipeId).IsNull();
        await Assert.That(detail.Snapshot).IsNull();
        await Assert.That(detail.Url).IsEqualTo("https://recipes.example/pie");
    }

    [Test]
    public async Task Deleting_twice_and_deleting_an_unknown_recipe_are_a_404_no_such_recipe()
    {
        var (site, _, _, _, _, recipeId) = Saved(version: 1);
        using var _ = site;
        var controller = Recipes(site);
        await controller.Delete(Household, recipeId, CancellationToken.None);

        var again = await controller.Delete(Household, recipeId, CancellationToken.None);
        var unknown = await controller.Delete(Household, Guid.NewGuid(), CancellationToken.None);

        foreach (var refused in new[] { again, unknown })
        {
            await Assert.That(StatusOf(refused)).IsEqualTo(StatusCodes.Status404NotFound);
            await Assert
                .That(ProblemOf(refused).Type)
                .IsEqualTo("urn:kungfood:problem:no-such-recipe");
        }
    }

    [Test]
    public async Task A_recipe_of_another_household_is_a_404_and_nothing_is_removed()
    {
        var (site, _, recipes, blobs, _, recipeId) = Saved(version: 1);
        using var _ = site;

        var refused = await Recipes(site, Guid.NewGuid())
            .Delete(Household, recipeId, CancellationToken.None);

        await Assert.That(StatusOf(refused)).IsEqualTo(StatusCodes.Status404NotFound);
        await Assert.That(await recipes.FindAsync(Household, recipeId)).IsNotNull();
        await Assert.That(blobs.Removed).IsEmpty();
    }

    private static (
        WebApplicationFactory<Program> Site,
        InMemoryImportRepository Imports,
        InMemoryRecipeRepository Recipes,
        RemovedBlobs Blobs,
        Guid ImportId,
        Guid RecipeId
    ) Saved(int version)
    {
        var imports = new InMemoryImportRepository();
        var recipes = new InMemoryRecipeRepository();
        var blobs = new RemovedBlobs();
        var site = new BuiltSite().WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IRecipeRepository>();
                services.AddSingleton<IRecipeRepository>(recipes);
                services.RemoveAll<IRecipePhotoRepository>();
                services.AddSingleton<IRecipePhotoRepository>(
                    new InMemoryRecipePhotoRepository(recipes)
                );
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

    private static DefaultHttpContext HttpOf(
        WebApplicationFactory<Program> site,
        Guid? household = null
    )
    {
        var http = new DefaultHttpContext
        {
            RequestServices = site.Services.CreateScope().ServiceProvider,
        };
        http.Features.Set(new CallerFeature(new Caller(Account, household ?? Household)));
        return http;
    }

    private static LiveRecipesController Recipes(
        WebApplicationFactory<Program> site,
        Guid? household = null
    )
    {
        var http = HttpOf(site, household);
        return new LiveRecipesController(http.RequestServices.GetRequiredService<IMessageBus>())
        {
            ControllerContext = new ControllerContext { HttpContext = http },
        };
    }

    private static LiveImportsController Imports(WebApplicationFactory<Program> site)
    {
        var http = HttpOf(site);
        return new LiveImportsController(http.RequestServices.GetRequiredService<IMessageBus>())
        {
            ControllerContext = new ControllerContext { HttpContext = http },
        };
    }

    private static ProblemDetails ProblemOf(ActionResult result) =>
        (ProblemDetails)((ObjectResult)result).Value!;

    private static int StatusOf(ActionResult result) =>
        ((ObjectResult)result).StatusCode ?? StatusCodes.Status200OK;
}
