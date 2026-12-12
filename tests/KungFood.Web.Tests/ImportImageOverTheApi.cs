using System.Text.Json;
using KungFood.Contracts;
using KungFood.Domain.Blobs;
using KungFood.Domain.Households;
using KungFood.Domain.Images;
using KungFood.Domain.Imports;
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
using WireImageState = KungFood.Contracts.ImportImageState;

namespace KungFood.Web.Tests;

// The real controllers and handlers behind the API host, with imports, recipes, photos and blobs held in memory.
public class ImportImageOverTheApi
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly Guid Household = Guid.NewGuid();
    private static readonly Guid Account = Guid.NewGuid();
    private static readonly byte[] Preview = [0x52, 0x49, 0x46, 0x46, 1, 2, 3];

    [Test]
    public async Task The_preview_is_streamed_as_webp_with_a_year_of_private_caching_and_no_sniffing()
    {
        var (site, importId, _) = await SiteAsync();
        using var disposed = site;

        var (controller, http) = Imports(site);
        var read = await controller.GetImage(Household, importId, "v1", CancellationToken.None);

        var file = (FileContentResult)read;
        await Assert.That(file.ContentType).IsEqualTo("image/webp");
        await Assert.That(file.FileContents).IsEquivalentTo(Preview);
        var cache = Microsoft.Net.Http.Headers.CacheControlHeaderValue.Parse(
            http.Response.Headers.CacheControl.ToString()
        );
        await Assert.That(cache.Private).IsTrue();
        await Assert.That(cache.MaxAge).IsEqualTo(TimeSpan.FromDays(365));
        await Assert.That(cache.Extensions.Any(e => e.Name == "immutable")).IsTrue();
        await Assert
            .That(http.Response.Headers.XContentTypeOptions.ToString())
            .IsEqualTo("nosniff");
    }

    [Test]
    public async Task Another_household_gets_a_404_no_such_import_and_an_import_without_a_kept_photo_a_404_no_such_import_image()
    {
        var (site, importId, imports) = await SiteAsync();
        using var disposed = site;
        var fetching = Guid.NewGuid();
        await imports.AddAsync(Household, Drafted(fetching, ImportImage.Fetching));
        var plain = Guid.NewGuid();
        await imports.AddAsync(Household, Drafted(plain, null));

        var theirs = await Imports(site, Guid.NewGuid())
            .Controller.GetImage(Household, importId, null, CancellationToken.None);
        var notYet = await Imports(site)
            .Controller.GetImage(Household, fetching, null, CancellationToken.None);
        var none = await Imports(site)
            .Controller.GetImage(Household, plain, null, CancellationToken.None);
        var unknown = await Imports(site)
            .Controller.GetImage(Household, Guid.NewGuid(), null, CancellationToken.None);

        await Assert.That(StatusOf(theirs)).IsEqualTo(StatusCodes.Status404NotFound);
        await Assert.That(ProblemOf(theirs).Type).IsEqualTo("urn:kungfood:problem:no-such-import");
        foreach (var refused in new[] { notYet, none })
        {
            await Assert.That(StatusOf(refused)).IsEqualTo(StatusCodes.Status404NotFound);
            await Assert
                .That(ProblemOf(refused).Type)
                .IsEqualTo("urn:kungfood:problem:no-such-import-image");
        }
        await Assert.That(ProblemOf(unknown).Type).IsEqualTo("urn:kungfood:problem:no-such-import");
    }

    [Test]
    public async Task The_import_reads_with_an_image_object_that_names_its_state_size_and_version_and_never_a_blob_or_address()
    {
        var (site, importId, imports) = await SiteAsync();
        using var disposed = site;
        var failed = Guid.NewGuid();
        await imports.AddAsync(
            Household,
            Drafted(failed, ImportImage.Failed(ImportImageFailure.TooSmall))
        );
        var plain = Guid.NewGuid();
        await imports.AddAsync(Household, Drafted(plain, null));

        var kept = Detail(
            await Imports(site).Controller.Get(Household, importId, CancellationToken.None)
        );
        var broke = Detail(
            await Imports(site).Controller.Get(Household, failed, CancellationToken.None)
        );
        var none = Detail(
            await Imports(site).Controller.Get(Household, plain, CancellationToken.None)
        );

        await Assert.That(kept.Image!.State).IsEqualTo(WireImageState.Kept);
        await Assert.That((kept.Image.Width, kept.Image.Height)).IsEqualTo((1536, 1536));
        await Assert.That(kept.Image.Version).IsNotEmpty();
        await Assert.That(kept.Image.FailureReason).IsNull();
        await Assert.That(broke.Image!.State).IsEqualTo(WireImageState.Failed);
        await Assert.That(broke.Image.FailureReason).IsNotNull();
        await Assert.That(none.Image).IsNull();
        await Assert.That(JsonSerializer.Serialize(none, Json)).DoesNotContain("\"image\"");
        await Assert
            .That(JsonSerializer.Serialize(kept.Image, Json))
            .IsEqualTo(
                $$"""{"state":"Kept","width":1536,"height":1536,"version":"{{kept.Image.Version}}","failureReason":null}"""
            );
    }

    [Test]
    public async Task Saving_keeps_the_photo_by_default_and_not_when_keep_photo_is_false()
    {
        var (site, importId, imports) = await SiteAsync();
        using var disposed = site;
        var second = Guid.NewGuid();
        await imports.AddAsync(Household, await KeptDraftAsync(site, second));

        var kept = await Recipes(site)
            .Create(
                Household,
                Body<NewRecipe>($$"""{"title":"Pie","importId":"{{importId}}"}"""),
                CancellationToken.None
            );
        var declined = await Recipes(site)
            .Create(
                Household,
                Body<NewRecipe>($$"""{"title":"Pie","importId":"{{second}}","keepPhoto":false}"""),
                CancellationToken.None
            );

        await Assert
            .That(ValueOf<RecipeDetail>(kept).Photo!.State)
            .IsEqualTo(PhotoState.Processing);
        await Assert.That(ValueOf<RecipeDetail>(declined).Photo).IsNull();
        var ready = await ReadyAsync(site, ValueOf<RecipeDetail>(kept).Id);
        await Assert.That(ready.State).IsEqualTo(PhotoState.Ready);
        await Assert.That((ready.Width, ready.Height)).IsEqualTo((1536, 1536));
    }

    private static ImportDraft Draft() =>
        ImportDraft.From(
            new ExtractedRecipe
            {
                Title = "Pie",
                Ingredients = ["1 apple"],
                ImageUrl = "https://recipes.example/pie.jpg",
                Method = ExtractedMethod.Microdata,
            }
        )!;

    private static Import Drafted(Guid id, ImportImage? image) =>
        new(
            id,
            new Uri("https://recipes.example/pie"),
            ImportStatus.Drafted,
            Account,
            DateTimeOffset.UnixEpoch,
            null,
            new PageSnapshot(
                new BlobId(Guid.NewGuid()),
                new Uri("https://recipes.example/pie"),
                DateTimeOffset.UnixEpoch,
                "ab",
                "text/html",
                3
            ),
            Draft(),
            Image: image
        );

    private static async Task<Import> KeptDraftAsync(WebApplicationFactory<Program> site, Guid id)
    {
        var blobs = site.Services.GetRequiredService<IBlobStore>();
        var original = await blobs.StoreAsync(
            Household,
            new Blob(ImageFixtures.Read("portrait-1536.jpg"), "image/jpeg")
        );
        var preview = await blobs.StoreAsync(Household, new Blob(Preview, "image/webp"));
        return Drafted(id, ImportImage.Kept(original, preview, ImageFormat.Jpeg, 1536, 1536));
    }

    private static async Task<(
        WebApplicationFactory<Program> Site,
        Guid ImportId,
        InMemoryImportRepository Imports
    )> SiteAsync()
    {
        var imports = new InMemoryImportRepository();
        var recipes = new InMemoryRecipeRepository();
        var blobs = new InMemoryBlobStore();
        var photos = new InMemoryRecipePhotoRepository(recipes);
        var site = new BuiltSite().WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IRecipeRepository>();
                services.AddSingleton<IRecipeRepository>(recipes);
                services.RemoveAll<IRecipePhotoRepository>();
                services.AddSingleton<IRecipePhotoRepository>(photos);
                services.RemoveAll<IImportRepository>();
                services.AddSingleton<IImportRepository>(imports);
                services.RemoveAll<IBlobStore>();
                services.AddSingleton<IBlobStore>(blobs);
            })
        );
        var id = Guid.NewGuid();
        await imports.AddAsync(Household, await KeptDraftAsync(site, id));
        return (site, id, imports);
    }

    private static async Task<RecipePhotoDetail> ReadyAsync(
        WebApplicationFactory<Program> site,
        Guid recipeId
    )
    {
        var deadline = DateTime.UtcNow.AddSeconds(180);
        while (true)
        {
            var read = await Recipes(site).Get(Household, recipeId, CancellationToken.None);
            var photo = ((RecipeDetail)((OkObjectResult)read.Result!).Value!).Photo;
            if (photo is { State: not PhotoState.Processing } || DateTime.UtcNow > deadline)
                return photo!;
            await Task.Delay(50);
        }
    }

    private static DefaultHttpContext HttpOf(WebApplicationFactory<Program> site, Guid? household)
    {
        var http = new DefaultHttpContext
        {
            RequestServices = site.Services.CreateScope().ServiceProvider,
        };
        http.Features.Set(new CallerFeature(new Caller(Account, household ?? Household)));
        return http;
    }

    private static (LiveImportsController Controller, DefaultHttpContext Http) Imports(
        WebApplicationFactory<Program> site,
        Guid? household = null
    )
    {
        var http = HttpOf(site, household);
        return (
            new LiveImportsController(http.RequestServices.GetRequiredService<IMessageBus>())
            {
                ControllerContext = new ControllerContext { HttpContext = http },
            },
            http
        );
    }

    private static LiveRecipesController Recipes(WebApplicationFactory<Program> site)
    {
        var http = HttpOf(site, null);
        return new LiveRecipesController(http.RequestServices.GetRequiredService<IMessageBus>())
        {
            ControllerContext = new ControllerContext { HttpContext = http },
        };
    }

    private static T Body<T>(string json) => JsonSerializer.Deserialize<T>(json, Json)!;

    private static T ValueOf<T>(ActionResult<T> result) => (T)((ObjectResult)result.Result!).Value!;

    private static ImportDetail Detail(ActionResult<ImportDetail> result) =>
        (ImportDetail)((OkObjectResult)result.Result!).Value!;

    private static ProblemDetails ProblemOf(ActionResult result) =>
        (ProblemDetails)((ObjectResult)result).Value!;

    private static int StatusOf(ActionResult result) =>
        ((ObjectResult)result).StatusCode ?? StatusCodes.Status200OK;
}
