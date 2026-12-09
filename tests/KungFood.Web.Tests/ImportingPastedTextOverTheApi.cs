using KungFood.Contracts;
using KungFood.Domain.Blobs;
using KungFood.Domain.Households;
using KungFood.Domain.Imports;
using KungFood.Repositories;
using KungFood.Web.Auth;
using KungFood.Web.Mapping;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Wolverine;
using LiveImportsController = KungFood.Web.Controllers.ImportsController;

namespace KungFood.Web.Tests;

// The real controller and handlers behind the API host, with imports held in memory.
public class ImportingPastedTextOverTheApi
{
    private static readonly Guid Household = Guid.NewGuid();
    private static readonly Guid Account = Guid.NewGuid();

    [Test]
    [Arguments(null, "", "urn:kungfood:problem:import-text-invalid")]
    [Arguments(null, "  \r\n ", "urn:kungfood:problem:import-text-invalid")]
    [Arguments(
        "https://recipes.example/pie",
        "Pie",
        "urn:kungfood:problem:import-source-ambiguous"
    )]
    [Arguments(null, null, "urn:kungfood:problem:import-url-invalid")]
    [Arguments("", null, "urn:kungfood:problem:import-url-invalid")]
    public async Task A_request_with_no_usable_text_or_both_sources_is_a_400_with_its_problem_type_and_records_nothing(
        string? url,
        string? text,
        string type
    )
    {
        var imports = new InMemoryImports();
        using var site = SiteWith(imports);

        var refused = await Imports(site)
            .Start(Household, new NewImport(url, text), CancellationToken.None);

        var response = (ObjectResult)refused.Result!;
        await Assert.That(response.StatusCode).IsEqualTo(StatusCodes.Status400BadRequest);
        await Assert.That(((ProblemDetails)response.Value!).Type).IsEqualTo(type);
        await Assert.That(imports.Count).IsEqualTo(0);
    }

    [Test]
    public async Task Text_over_the_limit_is_a_400_import_text_invalid()
    {
        var imports = new InMemoryImports();
        using var site = SiteWith(imports);

        var refused = await Imports(site)
            .Start(
                Household,
                new NewImport(null, new string('a', ImportRules.TextMaxLength + 1)),
                CancellationToken.None
            );

        var response = (ObjectResult)refused.Result!;
        await Assert.That(response.StatusCode).IsEqualTo(StatusCodes.Status400BadRequest);
        await Assert
            .That(((ProblemDetails)response.Value!).Type)
            .IsEqualTo("urn:kungfood:problem:import-text-invalid");
        await Assert.That(imports.Count).IsEqualTo(0);
    }

    [Test]
    public async Task A_drafted_text_import_has_its_kind_and_text_and_no_address_and_the_text_goes_once_it_is_saved()
    {
        var snapshot = new PageSnapshot(
            new BlobId(Guid.NewGuid()),
            null,
            DateTimeOffset.UnixEpoch,
            "ab",
            "text/plain",
            9,
            "utf-8"
        );
        var draft = ImportDraft.From(
            PastedTextReader.Read("Pie\nIngredients\n2 apples\nMethod\nBake.")
        )!;
        var pasted = new Import(
            Guid.NewGuid(),
            null,
            ImportStatus.Drafted,
            Account,
            DateTimeOffset.UnixEpoch,
            null,
            snapshot,
            draft,
            Kind: Domain.Imports.ImportSourceKind.Text,
            Text: "Pie\nIngredients\n2 apples\nMethod\nBake."
        );

        var drafted = pasted.ToDetail();
        var saved = (
            pasted with
            {
                Status = ImportStatus.Saved,
                RecipeId = Guid.NewGuid(),
            }
        ).ToDetail();

        await Assert.That(drafted.Kind).IsEqualTo(Contracts.ImportSourceKind.Text);
        await Assert.That(drafted.Url).IsNull();
        await Assert.That(drafted.Snapshot!.FinalUrl).IsNull();
        await Assert.That(drafted.Text).IsEqualTo("Pie\nIngredients\n2 apples\nMethod\nBake.");
        await Assert.That(drafted.Draft!.Method).IsEqualTo(ImportDraftMethod.PastedText);
        await Assert.That(drafted.Draft.Unsplit).IsFalse();
        await Assert.That(saved.Text).IsNull();
    }

    private static WebApplicationFactory<Program> SiteWith(InMemoryImports imports) =>
        new BuiltSite().WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IImportRepository>();
                services.AddSingleton<IImportRepository>(imports);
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
