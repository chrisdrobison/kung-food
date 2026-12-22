using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Aspire.Hosting.Testing;
using KungFood.Integration.Tests.Households;
using KungFood.Integration.Tests.Passkeys;
using KungFood.StandIns;
using KungFood.Testing;

namespace KungFood.Integration.Tests.Imports;

/// <summary>Importing a Drive file over HTTP against the stand-in Drive.</summary>
public class ImportingFromGoogleDrive
{
    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    private StandInGoogleDrive Drive => System.Drive;

    private static byte[] CreateStewDocx(string title) =>
        DocumentFixtures.CreateDocx(
            DocumentFixtures.CreateParagraph(title),
            DocumentFixtures.CreateParagraph("Ingredients"),
            DocumentFixtures.CreateParagraph("1 1/2 cups brown lentils, rinsed"),
            DocumentFixtures.CreateParagraph("2 tbsp olive oil"),
            DocumentFixtures.CreateParagraph("Method"),
            DocumentFixtures.CreateParagraph("1. Heat the oil in a pot."),
            DocumentFixtures.CreateParagraph("2. Add the lentils and simmer for 25 minutes.")
        );

    private static byte[] CreateCookbookDocx(string tag) =>
        DocumentFixtures.CreateDocx([
            .. new[] { "Lentil Soup", "Pear Tart", "Mushroom Risotto" }.SelectMany(dish =>
                new[]
                {
                    $"{dish} {tag}",
                    "Ingredients",
                    $"2 cups {dish.ToLowerInvariant()} base",
                    "1 tbsp salt",
                    "3 cloves garlic",
                    "4 eggs",
                    "Method",
                    "1. Mix everything together.",
                    "2. Cook until done.",
                }.Select(DocumentFixtures.CreateParagraph)
            ),
        ]);

    [Test]
    public async Task The_signed_in_member_is_given_what_the_picker_needs()
    {
        using var browser = CreateBrowser();
        await Register(browser, "Sam");

        var response = await browser.Get("/api/import-sources/google-drive");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var settings = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(settings.GetRawText())
            .IsEqualTo(
                $$"""{"clientId":"{{StandInGoogle.ClientId}}","apiKey":"{{StandInGoogleDrive.ApiKey}}","appId":"{{StandInGoogleDrive.AppId}}"}"""
            );
    }

    [Test]
    public async Task A_google_doc_is_exported_as_docx_with_the_members_token_and_drafted_from_its_text()
    {
        var id = Drive.AddDoc("Lentil Stew Doc", CreateStewDocx("Smoky Lentil Stew"));
        using var browser = CreateBrowser();
        await Register(browser, "Sam");
        var household = await GetHouseholdIdAsync(browser);

        var started = await PostDrive(browser, household, id);
        var settled = await WaitUntilSettledAsync(browser, household, started);

        var request = Drive.GetRequestsFor(id).Single(r => r.Path.Contains("/export"));
        await Assert.That(request.Authorization).IsEqualTo($"Bearer {StandInGoogleDrive.Token}");
        await Assert.That(request.Path).Contains(Uri.EscapeDataString(StandInGoogleDrive.DocxType));
        await Assert.That(settled.GetProperty("kind").GetString()).IsEqualTo("File");
        await Assert
            .That(settled.GetProperty("fileName").GetString())
            .IsEqualTo("Lentil Stew Doc.docx");
        await Assert.That(settled.GetProperty("driveFileId").GetString()).IsEqualTo(id);
        await Assert.That(settled.GetProperty("state").GetString()).IsEqualTo("Drafted");
        await Assert
            .That(settled.GetProperty("draft").GetProperty("title").GetString())
            .IsEqualTo("Smoky Lentil Stew");
    }

    [Test]
    public async Task A_pdf_is_downloaded_as_it_is_and_read_as_an_uploaded_pdf()
    {
        var id = Drive.AddFile("Stew.pdf", "application/pdf", DocumentFixtures.CreateStewPdf());
        using var browser = CreateBrowser();
        await Register(browser, "Sam");
        var household = await GetHouseholdIdAsync(browser);

        var settled = await WaitUntilSettledAsync(
            browser,
            household,
            await PostDrive(browser, household, id)
        );

        var requests = Drive.GetRequestsFor(id).Select(r => r.Path).ToList();
        await Assert.That(requests.Any(path => path.Contains("alt=media"))).IsTrue();
        await Assert.That(requests.Any(path => path.Contains("/export"))).IsFalse();
        await Assert
            .That(settled.GetProperty("snapshot").GetProperty("contentType").GetString())
            .IsEqualTo("application/pdf");
        await Assert
            .That(settled.GetProperty("draft").GetProperty("method").GetString())
            .IsEqualTo("DocumentText");
        await Assert.That(settled.GetProperty("driveFileId").GetString()).IsEqualTo(id);
    }

    [Test]
    public async Task A_doc_of_three_recipes_waits_for_a_choice_and_a_chosen_recipe_keeps_the_drive_file_to_its_recipe()
    {
        var id = Drive.AddDoc(
            "Family cookbook",
            CreateCookbookDocx(Guid.NewGuid().ToString("N")[..6])
        );
        using var browser = CreateBrowser();
        await Register(browser, "Sam");
        var household = await GetHouseholdIdAsync(browser);

        var waiting = await WaitUntilSettledAsync(
            browser,
            household,
            await PostDrive(browser, household, id)
        );
        await Assert.That(waiting.GetProperty("state").GetString()).IsEqualTo("NeedsChoice");
        var chosen = await browser.Post(
            $"/api/households/{household}/imports/{waiting.GetProperty("id").GetGuid()}/choices",
            new { indexes = new[] { 1 } }
        );
        var child = (await chosen.Content.ReadFromJsonAsync<JsonElement>())
            .EnumerateArray()
            .Single();
        var drafted = await WaitUntilSettledAsync(
            browser,
            household,
            child.GetProperty("id").GetGuid()
        );
        await Assert.That(drafted.GetProperty("driveFileId").GetString()).IsEqualTo(id);

        var created = await browser.Post(
            $"/api/households/{household}/recipes",
            new { title = "Pear Tart", importId = drafted.GetProperty("id").GetGuid() }
        );
        var recipeId = (await created.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("id")
            .GetGuid();
        var provenance = (
            await (
                await browser.Get($"/api/households/{household}/recipes/{recipeId}")
            ).Content.ReadFromJsonAsync<JsonElement>()
        ).GetProperty("provenance");

        await Assert.That(provenance.GetProperty("kind").GetString()).IsEqualTo("File");
        await Assert.That(provenance.GetProperty("driveFileId").GetString()).IsEqualTo(id);
        await Assert
            .That(provenance.GetProperty("fileName").GetString())
            .IsEqualTo("Family cookbook.docx");
    }

    [Test]
    public async Task A_token_drive_refuses_is_a_400_and_nothing_is_stored()
    {
        var id = Drive.AddFile("Stew.pdf", "application/pdf", DocumentFixtures.CreateStewPdf());
        using var browser = CreateBrowser();
        await Register(browser, "Sam");
        var household = await GetHouseholdIdAsync(browser);

        var response = await browser.Post(
            $"/api/households/{household}/imports/drive",
            new { fileId = id, accessToken = "an-expired-token" }
        );

        await AssertProblem(response, HttpStatusCode.BadRequest, "drive-access-expired");
        await Assert.That(await CountQueuedImportsAsync(browser, household)).IsEqualTo(0);
    }

    [Test]
    [Arguments(HttpStatusCode.NotFound)]
    [Arguments(HttpStatusCode.Forbidden)]
    public async Task A_file_drive_does_not_know_or_forbids_is_a_404_drive_file_unavailable(
        HttpStatusCode drive
    )
    {
        var id =
            drive == HttpStatusCode.NotFound
                ? Guid.NewGuid().ToString("N")
                : Drive.AddFailing(drive);
        using var browser = CreateBrowser();
        await Register(browser, "Sam");
        var household = await GetHouseholdIdAsync(browser);

        var response = await PostRawDrive(browser, household, id);

        await AssertProblem(response, HttpStatusCode.NotFound, "drive-file-unavailable");
        await Assert.That(await CountQueuedImportsAsync(browser, household)).IsEqualTo(0);
    }

    [Test]
    public async Task A_drive_that_fails_is_a_502_drive_unavailable()
    {
        var id = Drive.AddFailing(HttpStatusCode.InternalServerError);
        using var browser = CreateBrowser();
        await Register(browser, "Sam");
        var household = await GetHouseholdIdAsync(browser);

        var response = await PostRawDrive(browser, household, id);

        await AssertProblem(response, HttpStatusCode.BadGateway, "drive-unavailable");
    }

    [Test]
    public async Task An_id_that_could_change_the_path_is_a_404_and_no_call_reaches_drive()
    {
        using var browser = CreateBrowser();
        await Register(browser, "Sam");
        var household = await GetHouseholdIdAsync(browser);

        var response = await PostRawDrive(browser, household, "../evil/abc");

        await AssertProblem(response, HttpStatusCode.NotFound, "drive-file-unavailable");
        await Assert.That(Drive.Requests.Any(r => r.Path.Contains("evil"))).IsFalse();
    }

    [Test]
    public async Task A_google_sheet_is_a_400_import_file_invalid()
    {
        var id = Drive.AddSheet("Shopping");
        using var browser = CreateBrowser();
        await Register(browser, "Sam");
        var household = await GetHouseholdIdAsync(browser);

        var response = await PostRawDrive(browser, household, id);

        await AssertProblem(response, HttpStatusCode.BadRequest, "import-file-invalid");
        await Assert
            .That(Drive.GetRequestsFor(id).Any(r => r.Path.Contains("alt=media")))
            .IsFalse();
    }

    [Test]
    public async Task A_file_that_declares_a_size_over_the_limit_is_a_413_before_any_download()
    {
        var id = Drive.AddFile("Huge.pdf", "application/pdf", [1, 2, 3], 60L * 1024 * 1024);
        using var browser = CreateBrowser();
        await Register(browser, "Sam");
        var household = await GetHouseholdIdAsync(browser);

        var response = await PostRawDrive(browser, household, id);

        await AssertProblem(
            response,
            HttpStatusCode.RequestEntityTooLarge,
            "import-file-too-large"
        );
        await Assert
            .That(Drive.GetRequestsFor(id).Any(r => r.Path.Contains("alt=media")))
            .IsFalse();
    }

    [Test]
    public async Task A_file_that_declares_nothing_and_sends_more_than_the_limit_is_a_413()
    {
        var id = Drive.AddEndlessFile("Endless.pdf", "application/pdf", 50L * 1024 * 1024 + 1);
        using var browser = CreateBrowser();
        await Register(browser, "Sam");
        var household = await GetHouseholdIdAsync(browser);

        var response = await PostRawDrive(browser, household, id);

        await AssertProblem(
            response,
            HttpStatusCode.RequestEntityTooLarge,
            "import-file-too-large"
        );
    }

    [Test]
    public async Task A_google_doc_drive_will_not_export_for_its_size_is_a_413()
    {
        var id = Drive.AddUnexportableDoc("Enormous");
        using var browser = CreateBrowser();
        await Register(browser, "Sam");
        var household = await GetHouseholdIdAsync(browser);

        var response = await PostRawDrive(browser, household, id);

        await AssertProblem(
            response,
            HttpStatusCode.RequestEntityTooLarge,
            "import-file-too-large"
        );
    }

    [Test]
    public async Task A_text_file_is_a_400_import_file_invalid_as_an_upload_would_be()
    {
        var id = Drive.AddFile("notes.txt", "text/plain", "just some notes"u8.ToArray());
        using var browser = CreateBrowser();
        await Register(browser, "Sam");
        var household = await GetHouseholdIdAsync(browser);

        var response = await PostRawDrive(browser, household, id);

        await AssertProblem(response, HttpStatusCode.BadRequest, "import-file-invalid");
    }

    [Test]
    public async Task A_member_of_another_household_gets_a_404_and_drive_is_not_asked()
    {
        var id = Drive.AddFile("Stew.pdf", "application/pdf", DocumentFixtures.CreateStewPdf());
        using var sam = CreateBrowser();
        await Register(sam, "Sam");
        var household = await GetHouseholdIdAsync(sam);
        using var alex = CreateBrowser();
        await Register(alex, "Alex");

        var response = await PostRawDrive(alex, household, id);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(Drive.GetRequestsFor(id)).IsEmpty();
    }

    private static Task<HttpResponseMessage> PostRawDrive(
        Browser browser,
        Guid household,
        string fileId
    ) =>
        browser.Post(
            $"/api/households/{household}/imports/drive",
            new { fileId, accessToken = StandInGoogleDrive.Token }
        );

    private static async Task<Guid> PostDrive(Browser browser, Guid household, string fileId)
    {
        var started = await PostRawDrive(browser, household, fileId);
        await Assert.That(started.StatusCode).IsEqualTo(HttpStatusCode.Accepted);
        return (await started.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private static async Task<int> CountQueuedImportsAsync(Browser browser, Guid household) =>
        (
            await (
                await browser.Get($"/api/households/{household}/imports")
            ).Content.ReadFromJsonAsync<JsonElement>()
        ).GetArrayLength();

    private static async Task<JsonElement> WaitUntilSettledAsync(
        Browser browser,
        Guid household,
        Guid importId
    )
    {
        var deadline = DateTime.UtcNow.AddSeconds(60);
        while (true)
        {
            var response = await browser.Get($"/api/households/{household}/imports/{importId}");
            await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
            var import = await response.Content.ReadFromJsonAsync<JsonElement>();
            if (
                import.GetProperty("state").GetString() is not ("Queued" or "Fetched")
                || DateTime.UtcNow > deadline
            )
                return import;
            await Task.Delay(100);
        }
    }

    private static async Task AssertProblem(
        HttpResponseMessage response,
        HttpStatusCode status,
        string slug
    )
    {
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();

        await Assert.That(response.StatusCode).IsEqualTo(status);
        await Assert
            .That(response.Content.Headers.ContentType?.MediaType)
            .IsEqualTo("application/problem+json");
        await Assert
            .That(problem.GetProperty("type").GetString())
            .IsEqualTo($"urn:kungfood:problem:{slug}");
    }

    private static async Task<Guid> GetHouseholdIdAsync(Browser browser)
    {
        var response = await browser.Get("/api/households");
        return (await response.Content.ReadFromJsonAsync<List<HouseholdBody>>())!.Single().Id;
    }

    private Browser CreateBrowser() => new(System.App.GetEndpoint("web", "http"));

    private static async Task Register(Browser browser, string displayName)
    {
        var passkey = new SoftwareAuthenticator();
        var begin = await browser.Post(
            "/api/auth/register/begin",
            new
            {
                email = $"{displayName.ToLowerInvariant()}.{Guid.NewGuid():N}@example.com",
                displayName,
            }
        );
        await Assert.That(begin.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var finish = await browser.Post(
            "/api/auth/register/finish",
            passkey.Register(await begin.Content.ReadAsStringAsync(), browser.Origin)
        );
        await Assert.That(finish.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }
}
