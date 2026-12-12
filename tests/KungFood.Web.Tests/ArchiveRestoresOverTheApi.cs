using System.IO.Compression;
using System.Text;
using System.Text.Json;
using KungFood.Contracts;
using KungFood.Domain.Archives;
using KungFood.Domain.Households;
using KungFood.Repositories;
using KungFood.Testing;
using KungFood.Web.Archives;
using KungFood.Web.Auth;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Wolverine;
using LiveArchiveRestoresController = KungFood.Web.Controllers.ArchiveRestoresController;
using LiveExportController = KungFood.Web.Controllers.ExportController;
using LiveRecipesController = KungFood.Web.Controllers.RecipesController;

namespace KungFood.Web.Tests;

// The real controllers and handlers behind the API host, with recipes, cookbooks, blobs and restores held in memory.
public class ArchiveRestoresOverTheApi
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly Guid Household = Guid.NewGuid();
    private static readonly Guid Elsewhere = Guid.NewGuid();
    private static readonly Guid Account = Guid.NewGuid();

    private const string Pie = """
        {"title":"Apple Pie",
         "ingredientGroups":[{"name":"Crust","lines":[{"text":"1/3 cup butter","quantity":{"numerator":1,"denominator":3},"unit":"cup","food":"butter"}]}],
         "stepGroups":[{"steps":[{"text":"Rub the butter in."}]}],
         "tags":["Dessert"]}
        """;

    private static IFormFile Upload(byte[] content, string name = "kung-food-2026-12-07.zip") =>
        new FormFile(new MemoryStream(content), 0, content.Length, "file", name);

    [Test]
    public async Task An_archive_the_household_downloaded_is_a_202_and_ends_with_its_recipe_in_another_household()
    {
        using var site = Site();
        await MakeRecipe(site, Pie);
        var zip = await Download(site);

        var started = await Restores(site, Elsewhere)
            .Start(Elsewhere, Upload(zip), CancellationToken.None);

        var accepted = (AcceptedAtRouteResult)started.Result!;
        var detail = (ArchiveRestoreDetail)accepted.Value!;
        await Assert.That(accepted.RouteName).IsEqualTo("GetArchiveRestore");
        await Assert.That(detail.State).IsEqualTo(ArchiveRestoreState.Queued);
        await Assert.That(detail.FileName).IsEqualTo("kung-food-2026-12-07.zip");
        var done = await Settled(site, Elsewhere, detail.Id);
        await Assert.That(done.State).IsEqualTo(ArchiveRestoreState.Done);
        await Assert.That(done.Summary!.Added).IsEqualTo(1);
        await Assert.That(done.Summary.AlreadyHere).IsEqualTo(0);
        await Assert.That(done.Summary.Unreadable).IsEmpty();
        var recipes = site.Services.GetRequiredService<IRecipeRepository>();
        await Assert
            .That((await recipes.ListAsync(Elsewhere)).Single().Title)
            .IsEqualTo("Apple Pie");
        await Assert.That((await recipes.ListAsync(Household)).Count).IsEqualTo(1);

        var again = await Restores(site, Elsewhere)
            .Start(Elsewhere, Upload(zip), CancellationToken.None);
        var second = await Settled(
            site,
            Elsewhere,
            ((ArchiveRestoreDetail)((AcceptedAtRouteResult)again.Result!).Value!).Id
        );
        await Assert.That(second.Summary!.Added).IsEqualTo(0);
        await Assert.That(second.Summary.AlreadyHere).IsEqualTo(1);
        await Assert.That((await recipes.ListAsync(Elsewhere)).Count).IsEqualTo(1);
    }

    [Test]
    public async Task The_upload_is_read_with_asynchronous_reads_only()
    {
        using var site = Site();
        await MakeRecipe(site, Pie);
        var zip = await Download(site);
        var file = new FormFile(new AsyncOnlyReadStream(zip), 0, zip.Length, "file", "a.zip");

        var started = await Restores(site, Elsewhere)
            .Start(Elsewhere, file, CancellationToken.None);

        await Assert.That(started.Result).IsTypeOf<AcceptedAtRouteResult>();
    }

    [Test]
    public async Task A_missing_empty_or_not_a_zip_file_is_a_400_archive_invalid_and_keeps_nothing()
    {
        using var site = Site();
        var controller = Restores(site, Household);

        var missing = await controller.Start(Household, null, CancellationToken.None);
        var empty = await controller.Start(Household, Upload([]), CancellationToken.None);
        var text = await controller.Start(
            Household,
            Upload("not a zip"u8.ToArray()),
            CancellationToken.None
        );

        foreach (var refused in new[] { missing, empty, text })
        {
            var response = (ObjectResult)refused.Result!;
            await Assert.That(response.StatusCode).IsEqualTo(StatusCodes.Status400BadRequest);
            await Assert
                .That(((ProblemDetails)response.Value!).Type)
                .IsEqualTo("urn:kungfood:problem:archive-invalid");
        }
        await Assert
            .That(
                await site
                    .Services.GetRequiredService<IArchiveRestoreRepository>()
                    .ListAsync(Household, 10)
            )
            .IsEmpty();
        await Assert.That(site.Services.GetRequiredService<InMemoryBlobStore>().Count).IsEqualTo(0);
    }

    [Test]
    public async Task A_zip_that_is_not_a_Kung_Food_archive_is_refused_with_a_plain_reason()
    {
        using var site = Site();

        var refused = await Restores(site, Household)
            .Start(
                Household,
                Upload(Zip(("notes.txt", "hello"u8.ToArray()))),
                CancellationToken.None
            );

        var problem = (ProblemDetails)((ObjectResult)refused.Result!).Value!;
        await Assert.That(problem.Type).IsEqualTo("urn:kungfood:problem:archive-invalid");
        await Assert.That(problem.Detail).Contains("not a Kung Food archive");
    }

    [Test]
    public async Task A_zip_that_breaks_a_guard_is_a_400_with_the_guard_in_the_detail()
    {
        using var site = Site();
        var manifest = ("manifest.json", Manifest);

        var unsafeName = await Restores(site, Household)
            .Start(Household, Upload(Zip(manifest, ("../evil.txt", [1]))), CancellationToken.None);
        var tooBig = await Restores(site, Household)
            .Start(
                Household,
                Upload(Zip(manifest, ("photos/x.jpg", new byte[ArchiveRules.EntryMaxBytes + 1]))),
                CancellationToken.None
            );
        var tooMany = await Restores(site, Household)
            .Start(
                Household,
                Upload(
                    Zip([
                        manifest,
                        .. Enumerable
                            .Range(0, ArchiveRules.EntryCountMax)
                            .Select(n => ($"versions/x/{n}.json", (byte[])[1])),
                    ])
                ),
                CancellationToken.None
            );

        await Assert
            .That(((ProblemDetails)((ObjectResult)unsafeName.Result!).Value!).Detail)
            .Contains("outside the archive");
        await Assert
            .That(((ProblemDetails)((ObjectResult)tooBig.Result!).Value!).Detail)
            .Contains("20 MB");
        await Assert
            .That(((ProblemDetails)((ObjectResult)tooMany.Result!).Value!).Detail)
            .Contains("10,000");
    }

    [Test]
    public async Task A_file_over_the_size_cap_is_a_413_archive_too_large_and_keeps_nothing()
    {
        using var site = Site();
        var file = new FormFile(
            new MemoryStream(),
            0,
            ArchiveRules.UploadMaxBytes + 1,
            "file",
            "big.zip"
        );

        var refused = await Restores(site, Household)
            .Start(Household, file, CancellationToken.None);

        var response = (ObjectResult)refused.Result!;
        await Assert.That(response.StatusCode).IsEqualTo(StatusCodes.Status413PayloadTooLarge);
        await Assert
            .That(((ProblemDetails)response.Value!).Type)
            .IsEqualTo("urn:kungfood:problem:archive-too-large");
        await Assert.That(site.Services.GetRequiredService<InMemoryBlobStore>().Count).IsEqualTo(0);
    }

    [Test]
    public async Task A_request_declaring_a_body_over_the_limit_is_refused_before_it_is_read_and_one_within_passes()
    {
        var over = FilterContext(ArchiveSizeLimitAttribute.BodyLimit + 1);
        var within = FilterContext(1024);

        new ArchiveSizeLimitAttribute().OnResourceExecuting(over);
        new ArchiveSizeLimitAttribute().OnResourceExecuting(within);

        var response = (ObjectResult)over.Result!;
        await Assert.That(response.StatusCode).IsEqualTo(StatusCodes.Status413PayloadTooLarge);
        await Assert
            .That(((ProblemDetails)response.Value!).Type)
            .IsEqualTo("urn:kungfood:problem:archive-too-large");
        await Assert.That(within.Result).IsNull();
    }

    [Test]
    public async Task Another_household_reads_a_restore_as_a_404_and_lists_none()
    {
        using var site = Site();
        var started = await Restores(site, Household)
            .Start(Household, Upload(Good()), CancellationToken.None);
        var id = ((ArchiveRestoreDetail)((AcceptedAtRouteResult)started.Result!).Value!).Id;
        await Settled(site, Household, id);

        var theirs = await Restores(site, Elsewhere).Get(Elsewhere, id, CancellationToken.None);
        var listed = await Restores(site, Elsewhere).List(Elsewhere, CancellationToken.None);
        var mine = await Restores(site, Household).List(Household, CancellationToken.None);

        var problem = (ProblemDetails)((ObjectResult)theirs.Result!).Value!;
        await Assert.That(problem.Type).IsEqualTo("urn:kungfood:problem:no-such-archive-restore");
        await Assert.That(((ObjectResult)theirs.Result!).StatusCode).IsEqualTo(404);
        await Assert
            .That(((IReadOnlyList<ArchiveRestoreDetail>)((OkObjectResult)listed.Result!).Value!))
            .IsEmpty();
        await Assert
            .That(
                ((IReadOnlyList<ArchiveRestoreDetail>)((OkObjectResult)mine.Result!).Value!).Select(
                    r => r.Id
                )
            )
            .IsEquivalentTo([id]);
    }

    [Test]
    [Arguments("POST", "")]
    [Arguments("GET", "")]
    [Arguments("GET", "/9d8f0a58-0b4e-4a37-9c5b-2a3f6a1c7e10")]
    public async Task The_archive_endpoints_refuse_a_signed_out_request(string method, string path)
    {
        using var site = new BuiltSite();
        using var client = site.CreateClient();
        var request = new HttpRequestMessage(
            new HttpMethod(method),
            $"/api/households/{Guid.NewGuid()}/archive-restores{path}"
        );
        request.Headers.Add("X-KF-Request", "1");

        var response = await client.SendAsync(request);

        await Assert.That(response.StatusCode).IsEqualTo(System.Net.HttpStatusCode.Unauthorized);
    }

    private static readonly byte[] Manifest = Encoding.UTF8.GetBytes(
        """{"formatVersion":1,"exportedAt":"2026-12-07T09:00:00Z","household":"Test","counts":{}}"""
    );

    private static byte[] Good() => Zip(("manifest.json", Manifest));

    private static byte[] Zip(params (string Path, byte[] Bytes)[] entries)
    {
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
            foreach (var (path, bytes) in entries)
            {
                using var stream = zip.CreateEntry(path, CompressionLevel.Optimal).Open();
                stream.Write(bytes);
            }
        return buffer.ToArray();
    }

    private static async Task<ArchiveRestoreDetail> Settled(
        WebApplicationFactory<Program> site,
        Guid household,
        Guid id
    )
    {
        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (true)
        {
            var read = await Restores(site, household).Get(household, id, CancellationToken.None);
            var detail = (ArchiveRestoreDetail)((OkObjectResult)read.Result!).Value!;
            if (
                detail.State is ArchiveRestoreState.Done or ArchiveRestoreState.Failed
                || DateTime.UtcNow > deadline
            )
                return detail;
            await Task.Delay(20);
        }
    }

    private static async Task<byte[]> Download(WebApplicationFactory<Program> site)
    {
        var http = HttpOf(site, Household);
        http.Response.Body = new MemoryStream();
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
        return ((MemoryStream)http.Response.Body).ToArray();
    }

    private static async Task MakeRecipe(WebApplicationFactory<Program> site, string json)
    {
        var http = HttpOf(site, Household);
        var recipes = new LiveRecipesController(
            http.RequestServices.GetRequiredService<IMessageBus>()
        )
        {
            ControllerContext = new ControllerContext { HttpContext = http },
        };
        await recipes.Create(
            Household,
            JsonSerializer.Deserialize<NewRecipe>(json, Json)!,
            CancellationToken.None
        );
    }

    private static LiveArchiveRestoresController Restores(
        WebApplicationFactory<Program> site,
        Guid household
    )
    {
        var http = HttpOf(site, household);
        return new LiveArchiveRestoresController(
            http.RequestServices.GetRequiredService<IMessageBus>()
        )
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

    private static DefaultHttpContext HttpOf(WebApplicationFactory<Program> site, Guid household)
    {
        var http = new DefaultHttpContext
        {
            RequestServices = site.Services.CreateScope().ServiceProvider,
        };
        http.Features.Set(new CallerFeature(new Caller(Account, household)));
        return http;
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
                services.RemoveAll<IArchiveRestoreRepository>();
                services.AddSingleton<
                    IArchiveRestoreRepository,
                    InMemoryArchiveRestoreRepository
                >();
                services.RemoveAll<IBlobStore>();
                services.AddSingleton<InMemoryBlobStore>();
                services.AddSingleton<IBlobStore>(sp => sp.GetRequiredService<InMemoryBlobStore>());
            })
        );
}
