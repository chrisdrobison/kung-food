using System.Text.Json;
using KungFood.Contracts;
using KungFood.Domain.Blobs;
using KungFood.Domain.Households;
using KungFood.Domain.RecipePhotos;
using KungFood.Domain.Recipes;
using KungFood.Repositories;
using KungFood.Testing;
using KungFood.Web.Auth;
using KungFood.Web.Mapping;
using KungFood.Web.RecipePhotos;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Wolverine;
using LivePhotosController = KungFood.Web.Controllers.RecipePhotosController;
using LiveRecipesController = KungFood.Web.Controllers.RecipesController;

namespace KungFood.Web.Tests;

// The real controllers, handlers and image processor behind the API host, with recipes, photos and blobs held in memory.
public class RecipePhotosOverTheApi
{
    private static readonly Guid Household = Guid.NewGuid();
    private static readonly Guid Account = Guid.NewGuid();

    private static IFormFile Upload(byte[] content, string name = "photo.jpg") =>
        new FormFile(new MemoryStream(content), 0, content.Length, "file", name);

    [Test]
    public async Task A_photo_is_a_202_with_the_photo_processing_and_then_the_recipe_shows_it_ready()
    {
        var (site, recipeId, _) = Site();
        using var disposed = site;

        var put = await Photos(site)
            .Put(
                Household,
                recipeId,
                Upload(ImageFixtures.Read("heic-portrait-rotated.heic"), "IMG_0001.HEIC"),
                CancellationToken.None
            );

        var accepted = (AcceptedAtRouteResult)put.Result!;
        var detail = (RecipePhotoDetail)accepted.Value!;
        await Assert.That(accepted.RouteName).IsEqualTo("GetRecipe");
        await Assert.That(detail.State).IsEqualTo(PhotoState.Processing);
        await Assert.That((detail.Width, detail.Height)).IsEqualTo((1536, 2040));
        await Assert.That(detail.Placeholder).IsNull();
        await Assert.That(detail.Variants).IsEmpty();

        var ready = await ReadyAsync(site, recipeId);
        await Assert.That(ready.Placeholder).IsNotNull();
        await Assert.That(ready.Version).IsEqualTo(detail.Version);
        await Assert
            .That(ready.Variants.Select(v => v.Edge))
            .IsEquivalentTo([320, 640, 1280, 1920]);
        await Assert.That(ready.Variants.All(v => Math.Max(v.Width, v.Height) <= v.Edge)).IsTrue();
        await Assert.That(ready.Variants.Last().Height).IsEqualTo(1920);
        await Assert.That(ready.Variants.Last().Width).IsLessThan(1920);
    }

    [Test]
    public async Task A_ready_photo_is_streamed_with_its_type_a_year_of_private_caching_and_no_sniffing()
    {
        var (site, recipeId, _) = Site();
        using var disposed = site;
        await Photos(site)
            .Put(
                Household,
                recipeId,
                Upload(ImageFixtures.Read("portrait-1536.jpg")),
                CancellationToken.None
            );
        var ready = await ReadyAsync(site, recipeId);

        var (controller, http) = PhotosWithHttp(site);
        var avif = await controller.GetImage(
            Household,
            recipeId,
            "640.avif",
            ready.Version,
            CancellationToken.None
        );
        var (webpController, webpHttp) = PhotosWithHttp(site);
        var webp = await webpController.GetImage(
            Household,
            recipeId,
            "320.webp",
            ready.Version,
            CancellationToken.None
        );

        var file = (FileContentResult)avif;
        await Assert.That(file.ContentType).IsEqualTo("image/avif");
        await Assert.That(file.FileContents.Length).IsGreaterThan(100);
        var cache = Microsoft.Net.Http.Headers.CacheControlHeaderValue.Parse(
            http.Response.Headers.CacheControl.ToString()
        );
        await Assert.That(cache.Private).IsTrue();
        await Assert.That(cache.MaxAge).IsEqualTo(TimeSpan.FromDays(365));
        await Assert.That(cache.Extensions.Any(e => e.Name == "immutable")).IsTrue();
        await Assert
            .That(http.Response.Headers.XContentTypeOptions.ToString())
            .IsEqualTo("nosniff");
        await Assert.That(((FileContentResult)webp).ContentType).IsEqualTo("image/webp");
        await Assert
            .That(webpHttp.Response.Headers.XContentTypeOptions.ToString())
            .IsEqualTo("nosniff");
    }

    [Test]
    public async Task A_variant_that_is_not_a_token_of_the_photo_and_the_original_are_a_404_no_such_recipe_photo()
    {
        var (site, recipeId, _) = Site();
        using var disposed = site;
        await Photos(site)
            .Put(
                Household,
                recipeId,
                Upload(ImageFixtures.Read("portrait-1536.jpg")),
                CancellationToken.None
            );
        await ReadyAsync(site, recipeId);

        foreach (var token in new[] { "original", "2560.avif", "640.png", "../640.avif", "640" })
        {
            var refused = await Photos(site)
                .GetImage(Household, recipeId, token, null, CancellationToken.None);

            await Assert.That(StatusOf(refused)).IsEqualTo(StatusCodes.Status404NotFound);
            await Assert
                .That(ProblemOf(refused).Type)
                .IsEqualTo("urn:kungfood:problem:no-such-recipe-photo");
        }
    }

    [Test]
    public async Task Another_households_member_gets_the_404_of_a_missing_recipe_for_every_action_and_nothing_changes()
    {
        var (site, recipeId, blobs) = Site();
        using var disposed = site;
        await Photos(site)
            .Put(
                Household,
                recipeId,
                Upload(ImageFixtures.Read("portrait-1536.jpg")),
                CancellationToken.None
            );
        var ready = await ReadyAsync(site, recipeId);
        var stranger = Guid.NewGuid();
        var kept = blobs.Count;

        var image = await Photos(site, stranger)
            .GetImage(Household, recipeId, "640.avif", ready.Version, CancellationToken.None);
        var put = await Photos(site, stranger)
            .Put(
                Household,
                recipeId,
                Upload(ImageFixtures.Read("portrait-1536.jpg")),
                CancellationToken.None
            );
        var delete = await Photos(site, stranger)
            .Delete(Household, recipeId, CancellationToken.None);
        var missing = await Photos(site, stranger)
            .GetImage(Household, Guid.NewGuid(), "640.avif", ready.Version, CancellationToken.None);

        foreach (var refused in new[] { image, put.Result!, delete, missing })
        {
            await Assert.That(StatusOf(refused)).IsEqualTo(StatusCodes.Status404NotFound);
            await Assert
                .That(ProblemOf(refused).Type)
                .IsEqualTo("urn:kungfood:problem:no-such-recipe");
        }

        await Assert.That(blobs.Count).IsEqualTo(kept);
        await Assert.That((await ReadyAsync(site, recipeId)).Version).IsEqualTo(ready.Version);
    }

    [Test]
    public async Task Removing_a_photo_is_a_204_and_the_recipe_then_has_none_and_removing_again_is_a_404()
    {
        var (site, recipeId, blobs) = Site();
        using var disposed = site;
        await Photos(site)
            .Put(
                Household,
                recipeId,
                Upload(ImageFixtures.Read("portrait-1536.jpg")),
                CancellationToken.None
            );
        await ReadyAsync(site, recipeId);

        var deleted = await Photos(site).Delete(Household, recipeId, CancellationToken.None);
        var again = await Photos(site).Delete(Household, recipeId, CancellationToken.None);

        await Assert.That(deleted).IsTypeOf<NoContentResult>();
        await Assert.That(StatusOf(again)).IsEqualTo(StatusCodes.Status404NotFound);
        await Assert
            .That(ProblemOf(again).Type)
            .IsEqualTo("urn:kungfood:problem:no-such-recipe-photo");
        var read = await Recipes(site).Get(Household, recipeId, CancellationToken.None);
        await Assert.That(((RecipeDetail)((OkObjectResult)read.Result!).Value!).Photo).IsNull();
        await WaitForAsync(() => blobs.Count == 0);
        await Assert.That(blobs.Count).IsEqualTo(0);
    }

    [Test]
    public async Task A_file_that_is_not_a_photo_is_a_400_recipe_photo_invalid_and_stores_nothing()
    {
        var (site, recipeId, blobs) = Site();
        using var disposed = site;
        var controller = Photos(site);

        var missing = await controller.Put(Household, recipeId, null, CancellationToken.None);
        var empty = await controller.Put(Household, recipeId, Upload([]), CancellationToken.None);
        var text = await controller.Put(
            Household,
            recipeId,
            Upload("just text"u8.ToArray()),
            CancellationToken.None
        );
        var gif = await controller.Put(
            Household,
            recipeId,
            Upload("GIF89a\u0001\0\u0001\0\0\0\0;"u8.ToArray(), "photo.gif"),
            CancellationToken.None
        );

        foreach (var refused in new[] { missing, empty, text, gif })
        {
            await Assert.That(StatusOf(refused.Result!)).IsEqualTo(StatusCodes.Status400BadRequest);
            await Assert
                .That(ProblemOf(refused.Result!).Type)
                .IsEqualTo("urn:kungfood:problem:recipe-photo-invalid");
        }

        await Assert.That(blobs.Count).IsEqualTo(0);
    }

    [Test]
    public async Task A_file_over_fifteen_megabytes_is_a_413_recipe_photo_too_large_and_stores_nothing()
    {
        var (site, recipeId, blobs) = Site();
        using var disposed = site;

        var refused = await Photos(site)
            .Put(
                Household,
                recipeId,
                Upload(new byte[RecipePhotoRules.MaxBytes + 1]),
                CancellationToken.None
            );

        await Assert
            .That(StatusOf(refused.Result!))
            .IsEqualTo(StatusCodes.Status413PayloadTooLarge);
        await Assert
            .That(ProblemOf(refused.Result!).Type)
            .IsEqualTo("urn:kungfood:problem:recipe-photo-too-large");
        await Assert.That(blobs.Count).IsEqualTo(0);
    }

    [Test]
    public async Task A_request_declaring_a_body_over_the_limit_is_refused_before_it_is_read()
    {
        var context = FilterContext(RecipePhotoSizeLimitAttribute.BodyLimit + 1);

        new RecipePhotoSizeLimitAttribute().OnResourceExecuting(context);

        var response = (ObjectResult)context.Result!;
        await Assert.That(response.StatusCode).IsEqualTo(StatusCodes.Status413PayloadTooLarge);
        await Assert
            .That(((ProblemDetails)response.Value!).Type)
            .IsEqualTo("urn:kungfood:problem:recipe-photo-too-large");
    }

    [Test]
    public async Task A_request_within_the_limit_passes_the_filter()
    {
        var context = FilterContext(1024);

        new RecipePhotoSizeLimitAttribute().OnResourceExecuting(context);

        await Assert.That(context.Result).IsNull();
    }

    [Test]
    public async Task A_recipe_with_a_photo_carries_it_on_the_wire_and_one_without_has_no_photo_member()
    {
        var (site, recipeId, _) = Site();
        using var disposed = site;
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var without = await Recipes(site).Get(Household, recipeId, CancellationToken.None);
        var listedWithout = await Recipes(site).List(Household, null, null, CancellationToken.None);
        await Photos(site)
            .Put(
                Household,
                recipeId,
                Upload(ImageFixtures.Read("portrait-1536.jpg")),
                CancellationToken.None
            );
        var ready = await ReadyAsync(site, recipeId);

        var detail = (RecipeDetail)
            (
                (OkObjectResult)
                    (await Recipes(site).Get(Household, recipeId, CancellationToken.None)).Result!
            ).Value!;
        var listed = (
            (IReadOnlyList<RecipeListItem>)
                (
                    (OkObjectResult)
                        (
                            await Recipes(site).List(Household, null, null, CancellationToken.None)
                        ).Result!
                ).Value!
        )[0];

        using var bare = JsonDocument.Parse(
            JsonSerializer.Serialize(((OkObjectResult)without.Result!).Value, options)
        );
        using var bareList = JsonDocument.Parse(
            JsonSerializer.Serialize(((OkObjectResult)listedWithout.Result!).Value, options)
        );
        using var full = JsonDocument.Parse(JsonSerializer.Serialize(detail, options));
        await Assert.That(bare.RootElement.TryGetProperty("photo", out _)).IsFalse();
        await Assert.That(bareList.RootElement[0].TryGetProperty("photo", out _)).IsFalse();
        var photo = full.RootElement.GetProperty("photo");
        await Assert.That(photo.GetProperty("state").GetString()).IsEqualTo("Ready");
        await Assert.That(photo.GetProperty("width").GetInt32()).IsEqualTo(ready.Width);
        await Assert.That(photo.GetProperty("height").GetInt32()).IsEqualTo(ready.Height);
        await Assert
            .That(photo.GetProperty("placeholder").GetString())
            .IsEqualTo(ready.Placeholder);
        await Assert.That(photo.GetProperty("version").GetString()).IsEqualTo(ready.Version);
        await Assert.That(photo.GetProperty("variants").GetArrayLength()).IsEqualTo(4);
        await Assert
            .That(photo.GetProperty("variants")[0].GetProperty("edge").GetInt32())
            .IsEqualTo(320);
        await Assert
            .That(photo.GetProperty("failureReason").ValueKind)
            .IsEqualTo(JsonValueKind.Null);
        await Assert.That(listed.Photo!.Version).IsEqualTo(ready.Version);
    }

    [Test]
    public async Task A_failed_photo_says_why_in_a_sentence()
    {
        var photo = new RecipePhoto(
            Guid.NewGuid(),
            Guid.NewGuid(),
            new BlobId(Guid.NewGuid()),
            Domain.Images.ImageFormat.Jpeg,
            400,
            300,
            RecipePhotoState.Failed,
            Account,
            DateTimeOffset.UnixEpoch,
            Failure: RecipePhotoFailure.Damaged
        );

        var detail = photo.ToDetail();

        await Assert.That(detail.State).IsEqualTo(PhotoState.Failed);
        await Assert.That(detail.FailureReason).Contains("damaged");
        await Assert.That(detail.Variants).IsEmpty();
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

    private static async Task WaitForAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (!condition() && DateTime.UtcNow < deadline)
            await Task.Delay(20);
    }

    private static (
        WebApplicationFactory<Program> Site,
        Guid RecipeId,
        InMemoryBlobStore Blobs
    ) Site()
    {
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
                services.RemoveAll<IBlobStore>();
                services.AddSingleton<IBlobStore>(blobs);
            })
        );
        var recipeId = Guid.NewGuid();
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
                    1
                ),
                Account
            )
            .GetAwaiter()
            .GetResult();
        return (site, recipeId, blobs);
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

    private static (LivePhotosController Controller, DefaultHttpContext Http) PhotosWithHttp(
        WebApplicationFactory<Program> site,
        Guid? household = null
    )
    {
        var http = HttpOf(site, household);
        return (
            new LivePhotosController(http.RequestServices.GetRequiredService<IMessageBus>())
            {
                ControllerContext = new ControllerContext { HttpContext = http },
            },
            http
        );
    }

    private static LivePhotosController Photos(
        WebApplicationFactory<Program> site,
        Guid? household = null
    ) => PhotosWithHttp(site, household).Controller;

    private static LiveRecipesController Recipes(WebApplicationFactory<Program> site)
    {
        var http = HttpOf(site);
        return new LiveRecipesController(http.RequestServices.GetRequiredService<IMessageBus>())
        {
            ControllerContext = new ControllerContext { HttpContext = http },
        };
    }

    private static ResourceExecutingContext FilterContext(long contentLength)
    {
        var http = new DefaultHttpContext();
        http.Request.ContentLength = contentLength;
        return new ResourceExecutingContext(
            new ActionContext(http, new RouteData(), new ActionDescriptor()),
            [],
            []
        );
    }

    private static ProblemDetails ProblemOf(ActionResult result) =>
        (ProblemDetails)((ObjectResult)result).Value!;

    private static int StatusOf(ActionResult result) =>
        ((ObjectResult)result).StatusCode ?? StatusCodes.Status200OK;
}
