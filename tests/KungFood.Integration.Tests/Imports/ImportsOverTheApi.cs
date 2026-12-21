using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Aspire.Hosting.Testing;
using KungFood.Integration.Tests.Households;
using KungFood.Integration.Tests.Passkeys;
using KungFood.StandIns;
using KungFood.Testing;

namespace KungFood.Integration.Tests.Imports;

public class ImportsOverTheApi
{
    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task A_link_local_address_is_refused_by_the_real_page_fetcher_as_a_blocked_address()
    {
        using var browser = NewBrowser();
        await Register(browser, "Sam");
        var household = await HouseholdOf(browser);

        var started = await browser.Post(
            $"/api/households/{household}/imports",
            new { url = "http://169.254.169.254/recipe" }
        );
        var importId = (await started.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("id")
            .GetGuid();

        var settled = await Settled(browser, household, importId);

        await Assert.That(settled.GetProperty("state").GetString()).IsEqualTo("Failed");
        await Assert
            .That(settled.GetProperty("failure").GetProperty("code").GetString())
            .IsEqualTo("BlockedAddress");
    }

    [Test]
    public async Task A_page_with_no_recipe_data_is_drafted_from_its_text_by_the_model_marked_and_saved_only_after_the_member_confirms()
    {
        const string flatbreads = "Sunday Flatbreads Integration";
        System.Model.Answer(
            "PageGapsAnswer",
            flatbreads,
            $$"""{"title":"{{flatbreads}}","ingredients":[{"heading":null,"lines":["– 2 cups plain flour","1 tsp fine salt"]}],"steps":[{"heading":null,"steps":["Mix and knead.","Cook in a hot pan."]}]}"""
        );
        System.Model.Answer(
            "IngredientLinesAnswer",
            "– 2 cups plain flour",
            """{"lines":[{"index":0,"amount":"2","amountTo":null,"unit":"cups","food":"plain flour","note":null},{"index":1,"amount":"3","amountTo":null,"unit":null,"food":"salt","note":null}]}"""
        );
        await using var site = await StandInRecipeSite.StartAsync(
            new Dictionary<string, string>
            {
                ["/flatbread"] =
                    $"<html><body><h1>{flatbreads}</h1><ul><li>– 2 cups plain flour</li><li>1 tsp fine salt</li></ul><ol><li>Mix and knead.</li><li>Cook in a hot pan.</li></ol></body></html>",
            }
        );
        using var browser = NewBrowser();
        await Register(browser, "Sam");
        var household = await HouseholdOf(browser);

        var started = await browser.Post(
            $"/api/households/{household}/imports",
            new { url = site.UrlOf("/flatbread").AbsoluteUri }
        );
        var importId = (await started.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("id")
            .GetGuid();
        var settled = await Settled(browser, household, importId);

        await Assert.That(settled.GetProperty("state").GetString()).IsEqualTo("Drafted");
        var draft = settled.GetProperty("draft");
        await Assert.That(draft.GetProperty("method").GetString()).IsEqualTo("PageText");
        await Assert.That(draft.GetProperty("needsAiReview").GetBoolean()).IsTrue();
        var filled = draft.GetProperty("aiFilled");
        await Assert.That(filled.GetProperty("title").GetBoolean()).IsTrue();
        await Assert.That(filled.GetProperty("ingredients").GetBoolean()).IsTrue();
        await Assert.That(filled.GetProperty("steps").GetBoolean()).IsTrue();
        var lines = draft.GetProperty("ingredientGroups")[0].GetProperty("lines");
        await Assert.That(lines[0].GetProperty("suggestedByAi").GetBoolean()).IsTrue();
        await Assert.That(lines[0].GetProperty("unsure").GetBoolean()).IsFalse();
        await Assert.That(lines[0].GetProperty("unit").GetString()).IsEqualTo("cup");
        await Assert.That(lines[0].GetProperty("food").GetString()).IsEqualTo("plain flour");
        await Assert.That(lines[1].GetProperty("suggestedByAi").GetBoolean()).IsFalse();
        await Assert
            .That(
                System
                    .Model.Requests.Where(r => r.UserText.Contains(flatbreads))
                    .Select(r => r.SchemaName)
            )
            .IsEquivalentTo(["PageGapsAnswer"]);

        var body = new
        {
            title = flatbreads,
            importId,
            ingredientGroups = new[]
            {
                new
                {
                    name = (string?)null,
                    lines = new[] { new { text = "2 cups plain flour", food = "plain flour" } },
                },
            },
            stepGroups = new[]
            {
                new { name = (string?)null, steps = new[] { new { text = "Mix and knead." } } },
            },
        };
        var unconfirmed = await browser.Post($"/api/households/{household}/recipes", body);
        var confirmed = await browser.Post(
            $"/api/households/{household}/recipes",
            new
            {
                body.title,
                body.importId,
                body.ingredientGroups,
                body.stepGroups,
                aiReviewed = true,
            }
        );

        await AssertProblem(unconfirmed, HttpStatusCode.Conflict, "import-needs-ai-review");
        await Assert.That(confirmed.StatusCode).IsEqualTo(HttpStatusCode.Created);
        var provenance = (await confirmed.Content.ReadFromJsonAsync<JsonElement>()).GetProperty(
            "provenance"
        );
        await Assert.That(provenance.GetProperty("method").GetString()).IsEqualTo("PageText");
        await Assert.That(provenance.GetProperty("aiModel").GetString()).IsEqualTo("stand-in");
    }

    [Test]
    public async Task An_uploaded_pdf_is_kept_read_into_a_draft_and_saves_with_file_provenance_and_deleting_the_recipe_removes_it()
    {
        using var browser = NewBrowser();
        await Register(browser, "Sam");
        var household = await HouseholdOf(browser);
        var path = $"/api/households/{household}/imports/files";

        var wrongType = await browser.Post(
            path,
            Upload("not a recipe file"u8.ToArray(), "stew.pdf", "application/pdf")
        );
        var oldDoc = await browser.Post(
            path,
            Upload(DocumentFixtures.LegacyDoc(), "stew.doc", "application/msword")
        );
        var tooLarge = await browser.Post(
            path,
            Upload(
                [
                    .. "%PDF-"u8.ToArray(),
                    .. new byte[KungFood.Domain.Imports.ImportRules.FileMaxBytes],
                ],
                "big.pdf",
                "application/pdf"
            )
        );
        var started = await browser.Post(
            path,
            Upload(DocumentFixtures.StewPdf(), "docs/Stew.pdf", "application/octet-stream")
        );
        var importId = (await started.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("id")
            .GetGuid();
        var settled = await Settled(browser, household, importId);

        await AssertProblem(wrongType, HttpStatusCode.BadRequest, "import-file-invalid");
        await AssertProblem(oldDoc, HttpStatusCode.BadRequest, "import-file-invalid");
        await AssertProblem(
            tooLarge,
            HttpStatusCode.RequestEntityTooLarge,
            "import-file-too-large"
        );
        await Assert.That(started.StatusCode).IsEqualTo(HttpStatusCode.Accepted);
        await Assert.That(settled.GetProperty("state").GetString()).IsEqualTo("Drafted");
        await Assert.That(settled.GetProperty("kind").GetString()).IsEqualTo("File");
        await Assert.That(settled.GetProperty("fileName").GetString()).IsEqualTo("Stew.pdf");
        await Assert
            .That(settled.GetProperty("snapshot").GetProperty("contentType").GetString())
            .IsEqualTo("application/pdf");
        await Assert.That(settled.GetProperty("text").GetString()).Contains("Smoky Lentil Stew");
        var draft = settled.GetProperty("draft");
        await Assert.That(draft.GetProperty("method").GetString()).IsEqualTo("DocumentText");
        await Assert.That(draft.GetProperty("title").GetString()).IsEqualTo("Smoky Lentil Stew");

        var created = await browser.Post(
            $"/api/households/{household}/recipes",
            new { title = "Smoky Lentil Stew", importId }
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
        await Assert.That(provenance.GetProperty("fileName").GetString()).IsEqualTo("Stew.pdf");
        await Assert
            .That(provenance.GetProperty("sourceUrl").ValueKind)
            .IsEqualTo(JsonValueKind.Null);

        var deleted = await browser.Delete($"/api/households/{household}/recipes/{recipeId}");
        await Assert.That(deleted.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task An_uploaded_photo_is_read_by_the_model_into_a_draft_that_needs_confirming_and_saves_naming_the_model()
    {
        System.Model.Answer(
            "PageGapsAnswer",
            "The attached pages are one recipe",
            """{"title":"Photographed Soup","ingredients":[{"heading":null,"lines":["2 cups stock","1 onion, diced"]}],"steps":[{"heading":null,"steps":["Simmer the stock.","Add the onion."]}]}"""
        );
        using var browser = NewBrowser();
        await Register(browser, "Sam");
        var household = await HouseholdOf(browser);

        var started = await browser.Post(
            $"/api/households/{household}/imports/files",
            Upload(ImageFixtures.Read("photo-12mp.jpg"), "card.jpg", "image/jpeg")
        );
        var importId = (await started.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("id")
            .GetGuid();
        var settled = await Settled(browser, household, importId);

        await Assert.That(started.StatusCode).IsEqualTo(HttpStatusCode.Accepted);
        await Assert.That(settled.GetProperty("state").GetString()).IsEqualTo("Drafted");
        await Assert
            .That(settled.GetProperty("snapshot").GetProperty("contentType").GetString())
            .IsEqualTo("image/jpeg");
        await Assert.That(settled.GetProperty("text").ValueKind).IsEqualTo(JsonValueKind.Null);
        var draft = settled.GetProperty("draft");
        await Assert.That(draft.GetProperty("method").GetString()).IsEqualTo("ImageRead");
        await Assert.That(draft.GetProperty("needsAiReview").GetBoolean()).IsTrue();
        await Assert.That(draft.GetProperty("aiFilled").GetProperty("steps").GetBoolean()).IsTrue();

        var unconfirmed = await browser.Post(
            $"/api/households/{household}/recipes",
            new { title = "Photographed Soup", importId }
        );
        var confirmed = await browser.Post(
            $"/api/households/{household}/recipes",
            new
            {
                title = "Photographed Soup",
                importId,
                aiReviewed = true,
            }
        );
        await AssertProblem(unconfirmed, HttpStatusCode.Conflict, "import-needs-ai-review");
        await Assert.That(confirmed.StatusCode).IsEqualTo(HttpStatusCode.Created);
        var recipeId = (await confirmed.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("id")
            .GetGuid();
        var provenance = (
            await (
                await browser.Get($"/api/households/{household}/recipes/{recipeId}")
            ).Content.ReadFromJsonAsync<JsonElement>()
        ).GetProperty("provenance");
        await Assert.That(provenance.GetProperty("method").GetString()).IsEqualTo("ImageRead");
        await Assert.That(provenance.GetProperty("fileName").GetString()).IsEqualTo("card.jpg");
        await Assert.That(provenance.GetProperty("aiModel").GetString()).IsEqualTo("stand-in");
        await Assert
            .That(System.Model.Requests.Any(r => r.Body.Contains("data:image/jpeg;base64,")))
            .IsTrue();
    }

    private static MultipartFormDataContent Upload(byte[] content, string name, string type)
    {
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(type);
        return new MultipartFormDataContent { { file, "file", name } };
    }

    private static async Task<JsonElement> Settled(Browser browser, Guid household, Guid importId)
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

    private static async Task<Guid> HouseholdOf(Browser browser)
    {
        var response = await browser.Get("/api/households");
        return (await response.Content.ReadFromJsonAsync<List<HouseholdBody>>())!.Single().Id;
    }

    private Browser NewBrowser() => new(System.App.GetEndpoint("web", "http"));

    private static async Task Register(Browser browser, string displayName)
    {
        var passkey = new SoftwareAuthenticator();
        var begin = await browser.Post(
            "/api/auth/register/begin",
            new
            {
                email = $"{displayName.ToLowerInvariant().Replace(' ', '.')}.{Guid.NewGuid():N}@example.com",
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
