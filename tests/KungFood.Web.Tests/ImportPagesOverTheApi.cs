using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentResults;
using KungFood.Application.Imports;
using KungFood.Domain.Imports;
using KungFood.Web.Imports;
using static KungFood.Web.Tests.ImportApiFixtures;

namespace KungFood.Web.Tests;

/// <summary>
/// The page-from-the-browser endpoint and nothing behind it: the multipart binding, the size limit at the edge and each refusal a handler
/// can give. What is kept and drafted is tested on Postgres, in KungFood.Integration.Tests/Imports.
/// </summary>
public class ImportPagesOverTheApi
{
    private static readonly string PagesPath = $"{Root}/pages";

    private static MultipartFormDataContent BuildPageUpload(string? url, byte[]? html)
    {
        var form = new MultipartFormDataContent();
        if (url is not null)
            form.Add(new StringContent(url), "url");
        if (html is not null)
        {
            var page = new ByteArrayContent(html);
            page.Headers.ContentType = new MediaTypeHeaderValue("text/html");
            form.Add(page, "page", "page.html");
        }
        return form;
    }

    private static List<StartPageImport> CaptureStartPageImportCommands(
        EdgeOnlySite site,
        Result<Import> answer
    )
    {
        var got = new List<StartPageImport>();
        site.Bus.WhenInvokedMessageOf<StartPageImport>(c =>
            {
                got.Add(c);
                return true;
            })
            .RespondWith(answer);
        return got;
    }

    [Test]
    public async Task A_page_is_a_202_at_the_import_and_its_address_and_bytes_reach_the_command()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var html = "<html>é</html>"u8.ToArray();
        var fetched = CreateQueuedImport() with
        {
            Status = ImportStatus.Fetched,
            Snapshot = CreatePageSnapshot(Page),
        };
        site.Bus.WhenInvokedMessageOf<StartPageImport>(c =>
                c.Caller.HouseholdId == Household
                && c.Caller.AccountId == Sam
                && c.Url == "https://recipes.example/pie#top"
                && c.Html.SequenceEqual(html)
            )
            .RespondWith(Result.Ok(fetched));

        var response = await site.CreateClient(Sam)
            .PostAsync(PagesPath, BuildPageUpload("https://recipes.example/pie#top", html));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Accepted);
        await Assert.That(response.Headers.Location!.AbsolutePath).IsEqualTo($"{Root}/{ImportId}");
        var detail = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(detail.GetProperty("state").GetString()).IsEqualTo("Fetched");
        await Assert.That(detail.GetProperty("id").GetGuid()).IsEqualTo(ImportId);
    }

    [Test]
    public async Task A_missing_address_and_a_missing_part_reach_the_command_as_nothing()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var got = CaptureStartPageImportCommands(site, Result.Fail<Import>(new ImportUrlInvalid()));

        await site.CreateClient(Sam).PostAsync(PagesPath, BuildPageUpload(null, [1]));
        await site.CreateClient(Sam)
            .PostAsync(PagesPath, BuildPageUpload("https://recipes.example/pie", null));

        await Assert
            .That(got.Select(c => c.Url))
            .IsEquivalentTo([null, "https://recipes.example/pie"]);
        await Assert.That(got.Select(c => c.Html.Length)).IsEquivalentTo([1, 0]);
    }

    [Test]
    public async Task An_address_that_cannot_be_imported_is_a_400_import_url_invalid()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        CaptureStartPageImportCommands(site, Result.Fail<Import>(new ImportUrlInvalid()));

        var response = await site.CreateClient(Sam)
            .PostAsync(PagesPath, BuildPageUpload("nope", [1]));

        await AssertProblem(response, 400, "import-url-invalid");
    }

    [Test]
    public async Task A_blank_page_is_a_400_import_page_invalid_that_says_what_to_do()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        CaptureStartPageImportCommands(site, Result.Fail<Import>(new ImportPageInvalid()));

        var response = await site.CreateClient(Sam)
            .PostAsync(PagesPath, BuildPageUpload("https://recipes.example/pie", [32]));

        var problem = await AssertProblem(response, 400, "import-page-invalid");
        await Assert
            .That(problem.GetProperty("detail").GetString())
            .IsEqualTo("The page is empty. Open the recipe's page and try again.");
    }

    [Test]
    public async Task A_page_too_large_for_the_handler_is_a_413_import_page_too_large()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        CaptureStartPageImportCommands(site, Result.Fail<Import>(new ImportPageTooLarge()));

        var response = await site.CreateClient(Sam)
            .PostAsync(PagesPath, BuildPageUpload("https://recipes.example/pie", [1]));

        var problem = await AssertProblem(response, 413, "import-page-too-large");
        await Assert
            .That(problem.GetProperty("detail").GetString())
            .IsEqualTo(ImportPageSizeLimitAttribute.TooLargeDetail);
    }

    [Test]
    public async Task A_request_declaring_a_body_over_the_limit_is_a_413_before_it_is_read()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var got = CaptureStartPageImportCommands(site, Result.Ok(CreateQueuedImport()));

        var response = await site.CreateClient(Sam)
            .PostAsync(
                PagesPath,
                BuildPageUpload(
                    "https://recipes.example/pie",
                    new byte[ImportRules.PageMaxBytes + 2 * ImportFileSizeLimitAttribute.Framing]
                )
            );

        var problem = await AssertProblem(response, 413, "import-page-too-large");
        await Assert
            .That(problem.GetProperty("detail").GetString())
            .IsEqualTo(ImportPageSizeLimitAttribute.TooLargeDetail);
        await Assert.That(got).IsEmpty();
    }
}
