using KungFood.Contracts;
using KungFood.Domain.Blobs;
using KungFood.Domain.Households;
using KungFood.Domain.Imports;
using KungFood.Repositories;
using KungFood.Testing;
using KungFood.Web.Auth;
using KungFood.Web.Imports;
using KungFood.Web.Mapping;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Wolverine;
using LiveImportsController = KungFood.Web.Controllers.ImportsController;

namespace KungFood.Web.Tests;

// The real controller and handlers behind the API host, with imports held in memory and the real file reader.
public class ImportingAFileOverTheApi
{
    private static readonly Guid Household = Guid.NewGuid();
    private static readonly Guid Account = Guid.NewGuid();

    private static IFormFile Upload(byte[] content, string name = "stew.pdf") =>
        new FormFile(new MemoryStream(content), 0, content.Length, "file", name);

    [Test]
    public async Task A_pdf_is_a_202_with_the_queued_import_naming_its_file_and_having_no_address()
    {
        var imports = new InMemoryImports();
        using var site = SiteWith(imports);

        var started = await Imports(site)
            .StartFile(Household, Upload(DocumentFixtures.StewPdf()), CancellationToken.None);

        var accepted = (AcceptedAtRouteResult)started.Result!;
        var detail = (ImportDetail)accepted.Value!;
        await Assert.That(accepted.RouteName).IsEqualTo("GetImport");
        await Assert.That(detail.Kind).IsEqualTo(Contracts.ImportSourceKind.File);
        await Assert.That(detail.FileName).IsEqualTo("stew.pdf");
        await Assert.That(detail.Url).IsNull();
        await Assert.That(detail.State).IsEqualTo(ImportState.Queued);
        await Assert.That(detail.Snapshot!.ContentType).IsEqualTo("application/pdf");
        await Assert.That(imports.Count).IsEqualTo(1);
    }

    [Test]
    public async Task A_docx_is_accepted_by_its_content()
    {
        var imports = new InMemoryImports();
        using var site = SiteWith(imports);

        var started = await Imports(site)
            .StartFile(
                Household,
                Upload(DocumentFixtures.StewDocx(), "stew.docx"),
                CancellationToken.None
            );

        await Assert.That(started.Result).IsTypeOf<AcceptedAtRouteResult>();
    }

    [Test]
    [Arguments("photo-12mp.jpg", "image/jpeg")]
    [Arguments("heic-landscape.heic", "image/heic")]
    public async Task A_photo_is_accepted_by_its_content_whatever_its_name_says(
        string fixture,
        string contentType
    )
    {
        var imports = new InMemoryImports();
        using var site = SiteWith(imports);

        var started = await Imports(site)
            .StartFile(
                Household,
                Upload(ImageFixtures.Read(fixture), "card.pdf"),
                CancellationToken.None
            );

        var detail = (ImportDetail)((AcceptedAtRouteResult)started.Result!).Value!;
        await Assert.That(detail.Snapshot!.ContentType).IsEqualTo(contentType);
        await Assert.That(detail.Kind).IsEqualTo(Contracts.ImportSourceKind.File);
        await Assert.That(imports.Count).IsEqualTo(1);
    }

    [Test]
    public async Task A_png_is_accepted_and_a_gif_is_not()
    {
        using var site = SiteWith(new InMemoryImports());
        var png = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0 };

        var accepted = await Imports(site)
            .StartFile(Household, Upload(png, "card.png"), CancellationToken.None);
        var gif = await Imports(site)
            .StartFile(
                Household,
                Upload("GIF89a...."u8.ToArray(), "card.gif"),
                CancellationToken.None
            );

        await Assert.That(accepted.Result).IsTypeOf<AcceptedAtRouteResult>();
        var response = (ObjectResult)gif.Result!;
        await Assert.That(((ProblemDetails)response.Value!).Detail).Contains("photo");
    }

    [Test]
    public async Task A_draft_read_from_a_picture_is_an_image_read_marked_as_from_the_model()
    {
        var draft = ImportDraft.From(
            new ExtractedRecipe
            {
                Title = "Soup",
                Ingredients = ["1 onion"],
                StepSections = [new(null, ["Chop."])],
                Method = ExtractedMethod.ImageRead,
            }
        )!;
        var read = new Import(
            Guid.NewGuid(),
            null,
            ImportStatus.Drafted,
            Account,
            DateTimeOffset.UnixEpoch,
            null,
            null,
            draft with
            {
                AiFilled = new AiFilledParts(true, true, true),
                AiModels = ["a-model"],
            },
            Kind: Domain.Imports.ImportSourceKind.File,
            FileName: "card.jpg"
        );

        var detail = read.ToDetail();

        await Assert.That(detail.Draft!.Method).IsEqualTo(ImportDraftMethod.ImageRead);
        await Assert.That(detail.Draft.NeedsAiReview).IsTrue();
        await Assert.That(detail.Text).IsNull();
    }

    [Test]
    public async Task A_missing_empty_or_unsupported_file_is_a_400_import_file_invalid_and_records_nothing()
    {
        var imports = new InMemoryImports();
        using var site = SiteWith(imports);
        var controller = Imports(site);

        var missing = await controller.StartFile(Household, null, CancellationToken.None);
        var empty = await controller.StartFile(Household, Upload([]), CancellationToken.None);
        var text = await controller.StartFile(
            Household,
            Upload("just text"u8.ToArray(), "stew.pdf"),
            CancellationToken.None
        );

        foreach (var refused in new[] { missing, empty, text })
        {
            var response = (ObjectResult)refused.Result!;
            await Assert.That(response.StatusCode).IsEqualTo(StatusCodes.Status400BadRequest);
            await Assert
                .That(((ProblemDetails)response.Value!).Type)
                .IsEqualTo("urn:kungfood:problem:import-file-invalid");
        }

        await Assert.That(imports.Count).IsEqualTo(0);
    }

    [Test]
    public async Task An_old_doc_file_is_refused_with_a_detail_that_says_to_save_it_as_docx_or_pdf()
    {
        using var site = SiteWith(new InMemoryImports());

        var refused = await Imports(site)
            .StartFile(
                Household,
                Upload(DocumentFixtures.LegacyDoc(), "stew.doc"),
                CancellationToken.None
            );

        var problem = (ProblemDetails)((ObjectResult)refused.Result!).Value!;
        await Assert.That(problem.Detail).Contains(".docx");
        await Assert.That(problem.Detail).Contains("PDF");
    }

    [Test]
    public async Task A_file_over_ten_megabytes_is_a_413_import_file_too_large_and_records_nothing()
    {
        var imports = new InMemoryImports();
        using var site = SiteWith(imports);
        var big = new byte[ImportRules.FileMaxBytes + 1];
        "%PDF-"u8.CopyTo(big);

        var refused = await Imports(site).StartFile(Household, Upload(big), CancellationToken.None);

        var response = (ObjectResult)refused.Result!;
        await Assert.That(response.StatusCode).IsEqualTo(StatusCodes.Status413PayloadTooLarge);
        await Assert
            .That(((ProblemDetails)response.Value!).Type)
            .IsEqualTo("urn:kungfood:problem:import-file-too-large");
        await Assert.That(imports.Count).IsEqualTo(0);
    }

    [Test]
    public async Task A_request_declaring_a_body_over_the_limit_is_refused_before_it_is_read()
    {
        var context = FilterContext(ImportFileSizeLimitAttribute.BodyLimit + 1);

        new ImportFileSizeLimitAttribute().OnResourceExecuting(context);

        var response = (ObjectResult)context.Result!;
        await Assert.That(response.StatusCode).IsEqualTo(StatusCodes.Status413PayloadTooLarge);
        await Assert
            .That(((ProblemDetails)response.Value!).Type)
            .IsEqualTo("urn:kungfood:problem:import-file-too-large");
    }

    [Test]
    public async Task A_request_within_the_limit_passes_the_filter()
    {
        var context = FilterContext(1024);

        new ImportFileSizeLimitAttribute().OnResourceExecuting(context);

        await Assert.That(context.Result).IsNull();
    }

    [Test]
    public async Task A_drafted_file_import_has_its_kind_name_and_text_and_the_text_goes_once_it_is_saved()
    {
        var snapshot = new PageSnapshot(
            new BlobId(Guid.NewGuid()),
            null,
            DateTimeOffset.UnixEpoch,
            "ab",
            "application/pdf",
            9
        );
        var text = "Pie\nIngredients\n2 apples\nMethod\nBake.";
        var draft = ImportDraft.From(
            PastedTextReader.Read(text) with
            {
                Method = ExtractedMethod.DocumentText,
            }
        )!;
        var file = new Import(
            Guid.NewGuid(),
            null,
            ImportStatus.Drafted,
            Account,
            DateTimeOffset.UnixEpoch,
            null,
            snapshot,
            draft,
            Kind: Domain.Imports.ImportSourceKind.File,
            Text: text,
            FileName: "pie.pdf"
        );

        var drafted = file.ToDetail();
        var saved = (
            file with
            {
                Status = ImportStatus.Saved,
                RecipeId = Guid.NewGuid(),
            }
        ).ToDetail();

        await Assert.That(drafted.Kind).IsEqualTo(Contracts.ImportSourceKind.File);
        await Assert.That(drafted.FileName).IsEqualTo("pie.pdf");
        await Assert.That(drafted.Url).IsNull();
        await Assert.That(drafted.Text).IsEqualTo(text);
        await Assert.That(drafted.Draft!.Method).IsEqualTo(ImportDraftMethod.DocumentText);
        await Assert.That(saved.Text).IsNull();
    }

    [Test]
    [Arguments(ImportFailure.NoTextLayer, ImportFailureCode.NoTextLayer, "scan or a photo")]
    [Arguments(ImportFailure.Unreadable, ImportFailureCode.Unreadable, "could not be read")]
    [Arguments(ImportFailure.PasswordProtected, ImportFailureCode.PasswordProtected, "password")]
    [Arguments(ImportFailure.TooLong, ImportFailureCode.TooLong, "more pages or more text")]
    [Arguments(ImportFailure.NoTextLayer, ImportFailureCode.NoTextLayer, "AI model")]
    [Arguments(ImportFailure.NeedsModel, ImportFailureCode.NeedsModel, "A photo or a scan")]
    [Arguments(ImportFailure.TooManyPages, ImportFailureCode.TooManyPages, "more than 10 pages")]
    [Arguments(ImportFailure.TooManyImages, ImportFailureCode.TooManyImages, "more than 10")]
    public async Task A_failed_file_import_says_why_in_plain_words(
        ImportFailure failure,
        ImportFailureCode code,
        string phrase
    )
    {
        var import = new Import(
            Guid.NewGuid(),
            null,
            ImportStatus.Failed,
            Account,
            DateTimeOffset.UnixEpoch,
            failure,
            null,
            Kind: Domain.Imports.ImportSourceKind.File,
            FileName: "stew.pdf"
        );

        var detail = import.ToDetail();

        await Assert.That(detail.Failure!.Code).IsEqualTo(code);
        await Assert.That(detail.Failure.Message).Contains(phrase);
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

    private static WebApplicationFactory<Program> SiteWith(InMemoryImports imports) =>
        new BuiltSite().WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IImportRepository>();
                services.AddSingleton<IImportRepository>(imports);
                services.RemoveAll<IBlobStore>();
                services.AddSingleton<IBlobStore>(new InMemoryBlobStore());
            })
        );

    private static LiveImportsController Imports(WebApplicationFactory<Program> site)
    {
        var scope = site.Services.CreateScope();
        var http = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        http.Features.Set(new CallerFeature(new Caller(Account, Household)));
        return new LiveImportsController(http.RequestServices.GetRequiredService<IMessageBus>())
        {
            ControllerContext = new ControllerContext { HttpContext = http },
        };
    }
}
