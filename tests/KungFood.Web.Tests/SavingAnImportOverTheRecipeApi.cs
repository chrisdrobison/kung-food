using System.Text.Json;
using KungFood.Contracts;
using KungFood.Domain.Blobs;
using KungFood.Domain.Households;
using KungFood.Domain.Imports;
using KungFood.Kitchen;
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

// The real controllers and handlers behind the API host, with recipes and imports held in memory.
public class SavingAnImportOverTheRecipeApi
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly Guid Household = Guid.NewGuid();
    private static readonly Uri Final = new("https://recipes.example/pie-final");

    [Test]
    public async Task A_recipe_saved_from_an_import_reads_back_with_its_provenance_and_the_import_with_its_recipe()
    {
        var (site, _, importId) = Drafted();
        using var _ = site;

        var created = await Recipes(site)
            .Create(
                Household,
                Body<NewRecipe>($$"""{"title":"Pie","importId":"{{importId}}"}"""),
                CancellationToken.None
            );

        var detail = ValueOf<RecipeDetail>(created);
        await Assert.That(StatusOf(created)).IsEqualTo(StatusCodes.Status201Created);
        await Assert.That(detail.Provenance!.SourceUrl).IsEqualTo(Final.AbsoluteUri);
        await Assert.That(detail.Provenance.Method).IsEqualTo(ImportDraftMethod.Microdata);
        await Assert.That(detail.Provenance.ImportId).IsEqualTo(importId);
        await Assert.That(detail.Provenance.ParserVersion).IsEqualTo(IngredientLineParser.Version);
        var read = await Imports(site).Get(Household, importId, CancellationToken.None);
        await Assert.That(ValueOf<ImportDetail>(read).State).IsEqualTo(ImportState.Saved);
        await Assert.That(ValueOf<ImportDetail>(read).RecipeId).IsEqualTo(detail.Id);
        await Assert
            .That(JsonSerializer.Serialize(detail, Json))
            .Contains(
                "\"provenance\":{\"sourceUrl\":\"https://recipes.example/pie-final\",\"method\":\"Microdata\""
            );
    }

    [Test]
    public async Task A_provenance_in_the_request_is_ignored_and_a_recipe_without_an_import_has_none()
    {
        var (site, _, _) = Drafted();
        using var _ = site;

        var created = await Recipes(site)
            .Create(
                Household,
                Body<NewRecipe>(
                    """{"title":"Pie","provenance":{"sourceUrl":"https://evil.example/","parserVersion":9}}"""
                ),
                CancellationToken.None
            );

        await Assert.That(ValueOf<RecipeDetail>(created).Provenance).IsNull();
        await Assert
            .That(JsonSerializer.Serialize(ValueOf<RecipeDetail>(created), Json))
            .Contains("\"provenance\":null");
    }

    [Test]
    public async Task The_second_save_of_an_import_is_a_409_and_an_unknown_import_a_404_each_with_its_problem_type()
    {
        var (site, _, importId) = Drafted();
        using var _ = site;
        var recipes = Recipes(site);
        var first = $$"""{"title":"Pie","importId":"{{importId}}"}""";
        await recipes.Create(Household, Body<NewRecipe>(first), CancellationToken.None);

        var again = await recipes.Create(Household, Body<NewRecipe>(first), CancellationToken.None);
        var unknown = await recipes.Create(
            Household,
            Body<NewRecipe>($$"""{"title":"Pie","importId":"{{Guid.NewGuid()}}"}"""),
            CancellationToken.None
        );

        await Assert.That(StatusOf(again)).IsEqualTo(StatusCodes.Status409Conflict);
        await Assert
            .That(ProblemOf(again).Type)
            .IsEqualTo("urn:kungfood:problem:import-already-saved");
        await Assert.That(StatusOf(unknown)).IsEqualTo(StatusCodes.Status404NotFound);
        await Assert.That(ProblemOf(unknown).Type).IsEqualTo("urn:kungfood:problem:no-such-import");
    }

    [Test]
    public async Task An_import_with_no_draft_is_a_409_with_its_problem_type()
    {
        var (site, imports, _) = Drafted();
        using var _ = site;
        var queued = Guid.NewGuid();
        await imports.AddAsync(
            Household,
            new Import(
                queued,
                Final,
                ImportStatus.Queued,
                Guid.NewGuid(),
                DateTimeOffset.UnixEpoch,
                null,
                null
            )
        );

        var refused = await Recipes(site)
            .Create(
                Household,
                Body<NewRecipe>($$"""{"title":"Pie","importId":"{{queued}}"}"""),
                CancellationToken.None
            );

        await Assert.That(StatusOf(refused)).IsEqualTo(StatusCodes.Status409Conflict);
        await Assert
            .That(ProblemOf(refused).Type)
            .IsEqualTo("urn:kungfood:problem:import-has-no-draft");
    }

    private static (
        WebApplicationFactory<Program> Site,
        InMemoryImportRepository Imports,
        Guid ImportId
    ) Drafted()
    {
        var imports = new InMemoryImportRepository();
        var site = new BuiltSite().WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IRecipeRepository>();
                services.AddSingleton<IRecipeRepository, InMemoryRecipeRepository>();
                services.RemoveAll<IImportRepository>();
                services.AddSingleton<IImportRepository>(imports);
            })
        );
        var id = Guid.NewGuid();
        var draft = ImportDraft.From(
            new ExtractedRecipe
            {
                Title = "Pie",
                Ingredients = ["1 apple"],
                Method = ExtractedMethod.Microdata,
            }
        )!;
        var import = new Import(
            id,
            new Uri("https://recipes.example/pie"),
            ImportStatus.Drafted,
            Guid.NewGuid(),
            DateTimeOffset.UnixEpoch,
            null,
            new PageSnapshot(
                new BlobId(Guid.NewGuid()),
                Final,
                DateTimeOffset.UnixEpoch,
                "ab",
                "text/html",
                3
            ),
            draft
        );
        imports.AddAsync(Household, import).GetAwaiter().GetResult();
        return (site, imports, id);
    }

    private static HttpContext HttpOf(WebApplicationFactory<Program> site)
    {
        var scope = site.Services.CreateScope();
        var http = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        http.Features.Set(new CallerFeature(new Caller(Guid.NewGuid(), Household)));
        return http;
    }

    private static LiveRecipesController Recipes(WebApplicationFactory<Program> site)
    {
        var http = HttpOf(site);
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

    private static T Body<T>(string json) => JsonSerializer.Deserialize<T>(json, Json)!;

    private static T ValueOf<T>(ActionResult<T> result) => (T)((ObjectResult)result.Result!).Value!;

    private static ProblemDetails ProblemOf<T>(ActionResult<T> result) =>
        (ProblemDetails)((ObjectResult)result.Result!).Value!;

    private static int StatusOf<T>(ActionResult<T> result) =>
        ((ObjectResult)result.Result!).StatusCode ?? StatusCodes.Status200OK;
}
