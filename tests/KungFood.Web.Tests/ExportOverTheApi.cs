using System.IO.Compression;
using System.Text;
using System.Text.Json;
using KungFood.Contracts;
using KungFood.Domain.Blobs;
using KungFood.Domain.Households;
using KungFood.Domain.Images;
using KungFood.Domain.RecipePhotos;
using KungFood.Repositories;
using KungFood.Testing;
using KungFood.Web.Auth;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Wolverine;
using LiveExportController = KungFood.Web.Controllers.ExportController;
using LiveRecipesController = KungFood.Web.Controllers.RecipesController;

namespace KungFood.Web.Tests;

// The real controllers and handlers behind the API host, with recipes, photos, cookbooks and blobs held in memory.
public class ExportOverTheApi
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly Guid Household = Guid.NewGuid();
    private static readonly Guid Account = Guid.NewGuid();
    private static readonly Guid Elsewhere = Guid.NewGuid();

    private const string Pie = """
        {"title":"Apple Pie: the \"best\"",
         "ingredientGroups":[
           {"name":"Crust","lines":[{"text":"1/3 cup butter","quantity":{"numerator":1,"denominator":3},"unit":"cup","food":"butter"}]},
           {"lines":[{"text":"6 apples"}]}],
         "stepGroups":[
           {"name":"Crust","steps":[{"text":"Rub the butter in."}]},
           {"name":"Bake","steps":[{"text":"Bake 1 hour."}]}],
         "yield":{"amount":{"numerator":6,"denominator":1},"unit":"servings"},
         "prepMinutes":15,"cookMinutes":60,"totalMinutes":75,
         "tags":["Dessert","Fall"]}
        """;

    [Test]
    public async Task One_recipe_is_a_200_JSON_LD_attachment_named_after_the_recipe()
    {
        using var site = Site();
        var id = await MakeRecipe(site, Pie);

        var (http, _) = await Run(site, c =>
            c.DownloadRecipe(Household, id, CancellationToken.None)
        );

        await Assert.That(http.Response.StatusCode).IsEqualTo(StatusCodes.Status200OK);
        await Assert.That(http.Response.ContentType).IsEqualTo("application/ld+json");
        await Assert
            .That(http.Response.Headers.ContentDisposition.ToString())
            .IsEqualTo("attachment; filename=\"apple-pie-the-best.jsonld\"");
        using var document = JsonDocument.Parse(Body(http));
        var root = document.RootElement;
        await Assert.That(root.GetProperty("@type").GetString()).IsEqualTo("Recipe");
        await Assert
            .That(root.GetProperty("name").GetString())
            .IsEqualTo("Apple Pie: the \"best\"");
        await Assert.That(root.GetProperty("recipeYield").GetString()).IsEqualTo("6 servings");
        await Assert.That(root.GetProperty("totalTime").GetString()).IsEqualTo("PT1H15M");
        await Assert.That(root.GetProperty("keywords").GetString()).IsEqualTo("Dessert, Fall");
        await Assert.That(root.TryGetProperty("image", out _)).IsFalse();
    }

    [Test]
    public async Task The_file_is_what_the_recipe_page_reader_reads_back_from_a_page()
    {
        using var site = Site();
        var id = await MakeRecipe(site, Pie);
        var (http, _) = await Run(site, c =>
            c.DownloadRecipe(Household, id, CancellationToken.None)
        );
        var page =
            $"<html><head><script type=\"application/ld+json\">{Body(http)}</script></head><body></body></html>";

        var read = site
            .Services.GetRequiredService<IRecipePageReader>()
            .Read(page, new Uri("https://example.test/pie"));

        await Assert.That(read).IsNotNull();
        await Assert.That(read!.Title).IsEqualTo("Apple Pie: the \"best\"");
        await Assert
            .That(read.Ingredients)
            .IsEquivalentTo(
                ["1/3 cup butter", "6 apples"],
                TUnit.Assertions.Enums.CollectionOrdering.Matching
            );
        await Assert
            .That(read.StepSections.Select(s => (s.Name!, string.Join("|", s.Steps))))
            .IsEquivalentTo(
                [("Crust", "Rub the butter in."), ("Bake", "Bake 1 hour.")],
                TUnit.Assertions.Enums.CollectionOrdering.Matching
            );
        await Assert.That(read.Yield).IsEqualTo("6 servings");
        await Assert.That(read.PrepTime).IsEqualTo(TimeSpan.FromMinutes(15));
        await Assert.That(read.CookTime).IsEqualTo(TimeSpan.FromMinutes(60));
        await Assert.That(read.TotalTime).IsEqualTo(TimeSpan.FromMinutes(75));
        await Assert.That(read.Keywords).IsEquivalentTo(["Dessert, Fall"]);
    }

    [Test]
    public async Task A_recipe_that_is_not_there_or_is_another_households_is_a_404_problem()
    {
        using var site = Site();
        var id = await MakeRecipe(site, Pie);

        var (missing, _) = await Run(site, c =>
            c.DownloadRecipe(Household, Guid.NewGuid(), CancellationToken.None)
        );
        var (theirs, _) = await Run(
            site,
            c => c.DownloadRecipe(Elsewhere, id, CancellationToken.None),
            Elsewhere
        );

        await Assert.That(missing.Response.StatusCode).IsEqualTo(StatusCodes.Status404NotFound);
        await Assert.That(theirs.Response.StatusCode).IsEqualTo(StatusCodes.Status404NotFound);
    }

    [Test]
    public async Task The_household_is_a_zip_attachment_that_opens_and_holds_the_recipes_photo_versions_cookbooks_and_manifest()
    {
        using var site = Site();
        var id = await MakeRecipe(site, Pie);
        await MakeRecipe(site, """{"title":"Toast"}""");
        await Photograph(site, id, [0xFF, 0xD8, 0xFF, 1, 2, 3]);

        var (http, _) = await Run(site, c =>
            c.DownloadHousehold(Household, CancellationToken.None)
        );

        await Assert.That(http.Response.StatusCode).IsEqualTo(StatusCodes.Status200OK);
        await Assert.That(http.Response.ContentType).IsEqualTo("application/zip");
        await Assert
            .That(http.Response.Headers.ContentDisposition.ToString())
            .Matches(@"^attachment; filename=""kung-food-\d{4}-\d{2}-\d{2}\.zip""$");
        using var zip = new ZipArchive(
            new MemoryStream(((MemoryStream)http.Response.Body).ToArray())
        );
        var names = zip.Entries.Select(e => e.FullName).ToList();
        await Assert.That(names[0]).IsEqualTo("README.txt");
        await Assert.That(names[^1]).IsEqualTo("manifest.json");
        await Assert
            .That(names.Count(n => n.StartsWith("recipes/") && n.EndsWith(".jsonld")))
            .IsEqualTo(2);
        await Assert.That(names.Count(n => n.StartsWith("versions/"))).IsEqualTo(2);
        await Assert
            .That(names.Count(n => n.StartsWith("photos/") && n.EndsWith(".jpg")))
            .IsEqualTo(1);
        await Assert.That(names).Contains("cookbooks.json");
        using var manifest = JsonDocument.Parse(Read(zip, "manifest.json"));
        var counts = manifest.RootElement.GetProperty("counts");
        await Assert.That(counts.GetProperty("recipes").GetInt32()).IsEqualTo(2);
        await Assert.That(counts.GetProperty("photos").GetInt32()).IsEqualTo(1);
        await Assert
            .That(manifest.RootElement.GetProperty("household").GetString())
            .IsEqualTo("The Test household");
        var photo = zip.Entries.Single(e => e.FullName.StartsWith("photos/"));
        await Assert
            .That(Read(zip, photo.FullName))
            .IsEquivalentTo(new byte[] { 0xFF, 0xD8, 0xFF, 1, 2, 3 });
    }

    [Test]
    public async Task The_zip_is_written_with_asynchronous_writes_only_to_a_body_that_cannot_seek()
    {
        using var site = Site();
        var id = await MakeRecipe(site, Pie);
        await Photograph(site, id, new byte[100_000]);
        var http = HttpOf(site, Household);
        var body = new AsyncOnlyStream();
        http.Response.Body = body;
        var controller = new LiveExportController(
            http.RequestServices.GetRequiredService<IMessageBus>()
        )
        {
            ControllerContext = new ControllerContext { HttpContext = http },
        };

        var result = await controller.DownloadHousehold(Household, CancellationToken.None);
        await result.ExecuteResultAsync(
            new ActionContext(http, new RouteData(), new ActionDescriptor())
        );

        using var zip = new ZipArchive(new MemoryStream(body.Written));
        await Assert.That(zip.Entries.Count).IsEqualTo(6);
        await Assert
            .That(
                Read(zip, zip.Entries.Single(e => e.FullName.StartsWith("photos/")).FullName).Length
            )
            .IsEqualTo(100_000);
    }

    [Test]
    public async Task Another_households_member_gets_an_archive_with_none_of_the_recipes()
    {
        using var site = Site();
        await MakeRecipe(site, Pie);

        var (http, _) = await Run(
            site,
            c => c.DownloadHousehold(Elsewhere, CancellationToken.None),
            Elsewhere
        );

        using var zip = new ZipArchive(
            new MemoryStream(((MemoryStream)http.Response.Body).ToArray())
        );
        await Assert
            .That(zip.Entries.Select(e => e.FullName))
            .IsEquivalentTo(
                ["README.txt", "cookbooks.json", "manifest.json"],
                TUnit.Assertions.Enums.CollectionOrdering.Matching
            );
    }

    [Test]
    [Arguments("recipes/{r}/export")]
    [Arguments("export")]
    public async Task Asking_without_signing_in_is_a_401(string path)
    {
        using var site = new BuiltSite();
        using var client = site.CreateClient();
        var request = new HttpRequestMessage(
            HttpMethod.Get,
            $"/api/households/{Guid.NewGuid()}/{path.Replace("{r}", Guid.NewGuid().ToString())}"
        );

        var response = await client.SendAsync(request);

        await Assert.That(response.StatusCode).IsEqualTo(System.Net.HttpStatusCode.Unauthorized);
    }

    private static byte[] Read(ZipArchive zip, string name)
    {
        using var entry = zip.GetEntry(name)!.Open();
        using var buffer = new MemoryStream();
        entry.CopyTo(buffer);
        return buffer.ToArray();
    }

    private static string Body(DefaultHttpContext http) =>
        Encoding.UTF8.GetString(((MemoryStream)http.Response.Body).ToArray());

    private static async Task<(DefaultHttpContext Http, ActionResult Result)> Run(
        WebApplicationFactory<Program> site,
        Func<LiveExportController, Task<ActionResult>> action,
        Guid? household = null
    )
    {
        var http = HttpOf(site, household ?? Household);
        http.Response.Body = new MemoryStream();
        var controller = new LiveExportController(
            http.RequestServices.GetRequiredService<IMessageBus>()
        )
        {
            ControllerContext = new ControllerContext { HttpContext = http },
        };
        var result = await action(controller);
        await result.ExecuteResultAsync(
            new ActionContext(http, new RouteData(), new ActionDescriptor())
        );
        return (http, result);
    }

    private static async Task<Guid> MakeRecipe(WebApplicationFactory<Program> site, string json)
    {
        var http = HttpOf(site, Household);
        var recipes = new LiveRecipesController(
            http.RequestServices.GetRequiredService<IMessageBus>()
        )
        {
            ControllerContext = new ControllerContext { HttpContext = http },
        };
        var created = await recipes.Create(
            Household,
            JsonSerializer.Deserialize<NewRecipe>(json, Json)!,
            CancellationToken.None
        );
        return ((RecipeDetail)((ObjectResult)created.Result!).Value!).Id;
    }

    private static async Task Photograph(
        WebApplicationFactory<Program> site,
        Guid recipeId,
        byte[] bytes
    )
    {
        var original = await site
            .Services.GetRequiredService<IBlobStore>()
            .StoreAsync(Household, new Blob(bytes, "image/jpeg"));
        await site
            .Services.GetRequiredService<IRecipePhotoRepository>()
            .ReplaceAsync(
                Household,
                new RecipePhoto(
                    Guid.NewGuid(),
                    recipeId,
                    original,
                    ImageFormat.Jpeg,
                    10,
                    10,
                    RecipePhotoState.Ready,
                    Account,
                    DateTimeOffset.UtcNow
                )
            );
    }

    private static WebApplicationFactory<Program> Site() =>
        new BuiltSite().WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IRecipeRepository>();
                services.AddSingleton<IRecipeRepository, InMemoryRecipeRepository>();
                services.RemoveAll<IRecipePhotoRepository>();
                services.AddSingleton<IRecipePhotoRepository, InMemoryRecipePhotoRepository>();
                services.RemoveAll<IImportRepository>();
                services.AddSingleton<IImportRepository, InMemoryImportRepository>();
                services.RemoveAll<ICookbookRepository>();
                services.AddSingleton<ICookbookRepository, InMemoryCookbookRepository>();
                services.RemoveAll<IHouseholdRepository>();
                var households = InMemoryHouseholdRepository.WhereEveryHouseholdExists(
                    "The Test household"
                );
                services.AddSingleton<IHouseholdRepository>(households);
                var accounts = new InMemoryAccountRepository(households);
                accounts.Add(new Domain.Accounts.Account(Account, "sam@example.com", "Sam"));
                services.RemoveAll<IAccountRepository>();
                services.AddSingleton<IAccountRepository>(accounts);
                services.RemoveAll<IBlobStore>();
                services.AddSingleton<IBlobStore, InMemoryBlobStore>();
            })
        );

    private static DefaultHttpContext HttpOf(WebApplicationFactory<Program> site, Guid household)
    {
        var http = new DefaultHttpContext
        {
            RequestServices = site.Services.CreateScope().ServiceProvider,
        };
        http.Features.Set(new CallerFeature(new Caller(Account, household)));
        return http;
    }
}
