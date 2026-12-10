using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Aspire.Hosting.Testing;
using KungFood.Domain.Blobs;
using KungFood.Integration.Tests.Blobs;
using KungFood.Integration.Tests.Households;
using KungFood.Integration.Tests.Passkeys;
using KungFood.Integration.Tests.RowLevelSecurity;
using KungFood.Kitchen;
using KungFood.Repositories;
using KungFood.StandIns;
using KungFood.Testing;
using Microsoft.Extensions.DependencyInjection;
using TUnit.Assertions.Enums;

namespace KungFood.Integration.Tests.Imports;

public class ImportsOverTheApi
{
    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task An_import_is_queued_then_fetched_in_the_background_and_a_link_local_address_fails_with_a_readable_reason()
    {
        using var browser = NewBrowser();
        await Register(browser, "Sam");
        var household = await HouseholdOf(browser);

        var started = await browser.Post(
            $"/api/households/{household}/imports",
            new { url = "http://169.254.169.254/recipe" }
        );

        await Assert.That(started.StatusCode).IsEqualTo(HttpStatusCode.Accepted);
        var queued = await started.Content.ReadFromJsonAsync<JsonElement>();
        var importId = queued.GetProperty("id").GetGuid();
        await Assert
            .That(started.Headers.Location?.AbsolutePath)
            .IsEqualTo($"/api/households/{household}/imports/{importId}");
        await Assert
            .That(queued.GetProperty("url").GetString())
            .IsEqualTo("http://169.254.169.254/recipe");

        var settled = await Settled(browser, household, importId);

        await Assert.That(settled.GetProperty("state").GetString()).IsEqualTo("Failed");
        var failure = settled.GetProperty("failure");
        await Assert.That(failure.GetProperty("code").GetString()).IsEqualTo("BlockedAddress");
        await Assert.That(failure.GetProperty("message").GetString()).IsNotEmpty();
        await Assert
            .That(
                settled.TryGetProperty("snapshot", out var snapshot)
                    && snapshot.ValueKind != JsonValueKind.Null
            )
            .IsFalse();
    }

    [Test]
    public async Task A_page_with_json_ld_is_fetched_from_a_site_and_read_into_a_draft_that_reads_the_same_again()
    {
        await using var site = await StandInRecipeSite.StartAsync(
            new Dictionary<string, string> { ["/lentil-stew"] = Page("lentil-stew") }
        );
        using var browser = NewBrowser();
        await Register(browser, "Sam");
        var household = await HouseholdOf(browser);

        var started = await browser.Post(
            $"/api/households/{household}/imports",
            new { url = site.UrlOf("/lentil-stew").AbsoluteUri }
        );
        var importId = (await started.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("id")
            .GetGuid();
        var settled = await Settled(browser, household, importId);
        var again = await Settled(browser, household, importId);

        await Assert.That(settled.GetProperty("state").GetString()).IsEqualTo("Drafted");
        await Assert
            .That(settled.GetProperty("snapshot").GetProperty("contentType").GetString())
            .IsEqualTo("text/html");
        var draft = settled.GetProperty("draft");
        await Assert
            .That(draft.GetProperty("title").GetString())
            .IsEqualTo("Smoky Lentil & Tomato Stew");
        var lines = draft.GetProperty("ingredientGroups")[0].GetProperty("lines");
        await Assert.That(lines.GetArrayLength()).IsEqualTo(8);
        await Assert
            .That(lines[0].GetProperty("text").GetString())
            .IsEqualTo("1½ cups (300 g) brown lentils, rinsed");
        await Assert
            .That(lines[0].GetProperty("quantity").GetProperty("numerator").GetInt64())
            .IsEqualTo(3);
        await Assert
            .That(lines[0].GetProperty("quantity").GetProperty("denominator").GetInt64())
            .IsEqualTo(2);
        await Assert.That(lines[0].GetProperty("unit").GetString()).IsEqualTo("cup");
        await Assert.That(lines[0].GetProperty("food").GetString()).IsEqualTo("brown lentils");
        await Assert.That(lines[0].GetProperty("unsure").GetBoolean()).IsFalse();
        await Assert
            .That(draft.GetProperty("stepGroups")[0].GetProperty("steps").GetArrayLength())
            .IsEqualTo(4);
        await Assert.That(draft.GetProperty("method").GetString()).IsEqualTo("JsonLd");
        await Assert.That(draft.GetProperty("totalTimeSeconds").GetInt64()).IsEqualTo(55 * 60);
        await Assert
            .That(draft.GetProperty("completeness").GetProperty("hasSteps").GetBoolean())
            .IsTrue();
        await Assert.That(again.GetProperty("draft").GetRawText()).IsEqualTo(draft.GetRawText());
    }

    [Test]
    public async Task A_reviewed_draft_is_saved_as_a_recipe_with_provenance_once_and_the_import_says_which()
    {
        await using var site = await StandInRecipeSite.StartAsync(
            new Dictionary<string, string> { ["/lentil-stew"] = Page("lentil-stew") }
        );
        using var browser = NewBrowser();
        await Register(browser, "Sam");
        var household = await HouseholdOf(browser);
        var started = await browser.Post(
            $"/api/households/{household}/imports",
            new { url = site.UrlOf("/lentil-stew").AbsoluteUri }
        );
        var importId = (await started.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("id")
            .GetGuid();
        var settled = await Settled(browser, household, importId);
        var body = new
        {
            title = "My stew",
            importId,
            provenance = new { sourceUrl = "https://evil.example/", parserVersion = 99 },
            ingredientGroups = new[]
            {
                new
                {
                    name = (string?)null,
                    lines = new[] { new { text = "2 onions", food = "onions" } },
                },
            },
            stepGroups = new[]
            {
                new { name = (string?)null, steps = new[] { new { text = "Stew." } } },
            },
        };

        var created = await browser.Post($"/api/households/{household}/recipes", body);
        var recipe = await created.Content.ReadFromJsonAsync<JsonElement>();
        var read = await browser.Get(
            $"/api/households/{household}/recipes/{recipe.GetProperty("id").GetGuid()}"
        );
        var import = await (
            await browser.Get($"/api/households/{household}/imports/{importId}")
        ).Content.ReadFromJsonAsync<JsonElement>();
        var again = await browser.Post($"/api/households/{household}/recipes", body);
        var unknown = await browser.Post(
            $"/api/households/{household}/recipes",
            new { title = "Other", importId = Guid.NewGuid() }
        );

        await Assert.That(created.StatusCode).IsEqualTo(HttpStatusCode.Created);
        var provenance = (await read.Content.ReadFromJsonAsync<JsonElement>()).GetProperty(
            "provenance"
        );
        await Assert
            .That(provenance.GetProperty("sourceUrl").GetString())
            .IsEqualTo(settled.GetProperty("snapshot").GetProperty("finalUrl").GetString());
        await Assert.That(provenance.GetProperty("method").GetString()).IsEqualTo("JsonLd");
        await Assert.That(provenance.GetProperty("importId").GetGuid()).IsEqualTo(importId);
        await Assert
            .That(provenance.GetProperty("parserVersion").GetInt32())
            .IsEqualTo(IngredientLineParser.Version);
        await Assert.That(import.GetProperty("state").GetString()).IsEqualTo("Saved");
        await Assert
            .That(import.GetProperty("recipeId").GetGuid())
            .IsEqualTo(recipe.GetProperty("id").GetGuid());
        await AssertProblem(again, HttpStatusCode.Conflict, "import-already-saved");
        await AssertProblem(unknown, HttpStatusCode.NotFound, "no-such-import");
    }

    [Test]
    public async Task The_photo_of_a_page_is_copied_in_the_background_shown_privately_and_becomes_the_recipes_ready_photo_when_saved()
    {
        await using var site = await StandInRecipeSite.StartAsync(
            new Dictionary<string, string> { ["/lentil-stew"] = Page("lentil-stew") },
            new Dictionary<string, byte[]>
            {
                ["/images/lentil-stew.jpg"] = ImageFixtures.Read("portrait-1536.jpg"),
            }
        );
        using var browser = NewBrowser();
        await Register(browser, "Sam");
        var household = await HouseholdOf(browser);
        var started = await browser.Post(
            $"/api/households/{household}/imports",
            new { url = site.UrlOf("/lentil-stew").AbsoluteUri }
        );
        var importId = (await started.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("id")
            .GetGuid();

        var settled = await ImageSettled(browser, household, importId);

        var image = settled.GetProperty("image");
        await Assert.That(settled.GetProperty("state").GetString()).IsEqualTo("Drafted");
        await Assert.That(image.GetProperty("state").GetString()).IsEqualTo("Kept");
        await Assert.That(image.GetProperty("width").GetInt32()).IsEqualTo(1536);
        await Assert.That(image.GetProperty("height").GetInt32()).IsEqualTo(2040);
        var preview = await browser.Get(
            $"/api/households/{household}/imports/{importId}/image?v={image.GetProperty("version").GetString()}"
        );
        await Assert.That(preview.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(preview.Content.Headers.ContentType?.MediaType).IsEqualTo("image/webp");
        await Assert.That(preview.Headers.CacheControl!.Private).IsTrue();
        await Assert
            .That(preview.Headers.GetValues("X-Content-Type-Options").Single())
            .IsEqualTo("nosniff");

        using var stranger = NewBrowser();
        await Register(stranger, "Kim");
        var theirs = await stranger.Get($"/api/households/{household}/imports/{importId}/image");
        await Assert.That(theirs.StatusCode).IsEqualTo(HttpStatusCode.NotFound);

        var created = await browser.Post(
            $"/api/households/{household}/recipes",
            new
            {
                title = "My stew",
                importId,
                keepPhoto = true,
                ingredientGroups = new[]
                {
                    new
                    {
                        name = (string?)null,
                        lines = new[] { new { text = "2 onions", food = "onions" } },
                    },
                },
                stepGroups = new[]
                {
                    new { name = (string?)null, steps = new[] { new { text = "Stew." } } },
                },
            }
        );
        var recipe = await created.Content.ReadFromJsonAsync<JsonElement>();
        var recipeId = recipe.GetProperty("id").GetGuid();
        await Assert.That(created.StatusCode).IsEqualTo(HttpStatusCode.Created);
        var photo = await PhotoReady(browser, household, recipeId);
        await Assert.That(photo.GetProperty("state").GetString()).IsEqualTo("Ready");
        var served = await browser.Get(
            $"/api/households/{household}/recipes/{recipeId}/photo/640.webp?v={photo.GetProperty("version").GetString()}"
        );
        await Assert.That(served.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var after = await (
            await browser.Get($"/api/households/{household}/imports/{importId}")
        ).Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(after.GetProperty("state").GetString()).IsEqualTo("Saved");
        await Assert.That(after.TryGetProperty("image", out _)).IsFalse();
        await Assert
            .That(
                (
                    await browser.Get($"/api/households/{household}/imports/{importId}/image")
                ).StatusCode
            )
            .IsEqualTo(HttpStatusCode.NotFound);
    }

    [Test]
    public async Task A_page_whose_image_cannot_be_fetched_still_offers_its_draft_with_a_failed_image()
    {
        await using var site = await StandInRecipeSite.StartAsync(
            new Dictionary<string, string> { ["/lentil-stew"] = Page("lentil-stew") }
        );
        using var browser = NewBrowser();
        await Register(browser, "Pat");
        var household = await HouseholdOf(browser);
        var started = await browser.Post(
            $"/api/households/{household}/imports",
            new { url = site.UrlOf("/lentil-stew").AbsoluteUri }
        );
        var importId = (await started.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("id")
            .GetGuid();

        var settled = await ImageSettled(browser, household, importId);

        await Assert.That(settled.GetProperty("state").GetString()).IsEqualTo("Drafted");
        await Assert
            .That(settled.GetProperty("draft").GetProperty("title").GetString())
            .IsNotEmpty();
        await Assert
            .That(settled.GetProperty("image").GetProperty("state").GetString())
            .IsEqualTo("Failed");
        await Assert
            .That(
                (
                    await browser.Get($"/api/households/{household}/imports/{importId}/image")
                ).StatusCode
            )
            .IsEqualTo(HttpStatusCode.NotFound);
    }

    private static async Task<JsonElement> ImageSettled(
        Browser browser,
        Guid household,
        Guid importId
    )
    {
        var deadline = DateTime.UtcNow.AddSeconds(60);
        while (true)
        {
            var import = await Settled(browser, household, importId);
            if (
                import.GetProperty("state").GetString() != "Drafted"
                || !import.TryGetProperty("image", out var image)
                || image.GetProperty("state").GetString() != "Fetching"
                || DateTime.UtcNow > deadline
            )
                return import;
            await Task.Delay(100);
        }
    }

    private static async Task<JsonElement> PhotoReady(
        Browser browser,
        Guid household,
        Guid recipeId
    )
    {
        var deadline = DateTime.UtcNow.AddSeconds(180);
        while (true)
        {
            var recipe = await (
                await browser.Get($"/api/households/{household}/recipes/{recipeId}")
            ).Content.ReadFromJsonAsync<JsonElement>();
            var photo = recipe.GetProperty("photo");
            if (
                photo.GetProperty("state").GetString() != "Processing"
                || DateTime.UtcNow > deadline
            )
                return photo;
            await Task.Delay(100);
        }
    }

    [Test]
    public async Task Deleting_an_imported_recipe_removes_it_and_its_page_and_leaves_the_import_saying_so()
    {
        await using var site = await StandInRecipeSite.StartAsync(
            new Dictionary<string, string> { ["/lentil-stew"] = Page("lentil-stew") }
        );
        using var browser = NewBrowser();
        using var other = NewBrowser();
        await Register(browser, "Sam");
        await Register(other, "Alex");
        var household = await HouseholdOf(browser);
        var otherHousehold = await HouseholdOf(other);
        var importId = await SavedImport(browser, household, site.UrlOf("/lentil-stew"));
        var snapshot = await SnapshotOf(importId);
        using var blobHost = RunningBlobStore.Host(System, "blobs");
        var blobs = blobHost.Services.GetRequiredService<IBlobStore>();
        var recipeId = (
            await (
                await browser.Get($"/api/households/{household}/imports/{importId}")
            ).Content.ReadFromJsonAsync<JsonElement>()
        )
            .GetProperty("recipeId")
            .GetGuid();
        var recipeUrl = $"/api/households/{household}/recipes/{recipeId}";
        await browser.Put(recipeUrl, new { version = 1, title = "My own stew" });

        var byOther = await other.Delete($"/api/households/{otherHousehold}/recipes/{recipeId}");
        var heldBefore = await blobs.ReadAsync(household, snapshot);
        var deleted = await browser.Delete(recipeUrl);
        var again = await browser.Delete(recipeUrl);

        await AssertProblem(byOther, HttpStatusCode.NotFound, "no-such-recipe");
        await Assert.That(heldBefore).IsNotNull();
        await Assert.That(deleted.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await AssertProblem(again, HttpStatusCode.NotFound, "no-such-recipe");
        await Assert
            .That((await browser.Get(recipeUrl)).StatusCode)
            .IsEqualTo(HttpStatusCode.NotFound);
        var list = await (
            await browser.Get($"/api/households/{household}/recipes")
        ).Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(list.GetArrayLength()).IsEqualTo(0);
        await Assert.That(await blobs.ReadAsync(household, snapshot)).IsNull();
        var read = await (
            await browser.Get($"/api/households/{household}/imports/{importId}")
        ).Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(read.GetProperty("state").GetString()).IsEqualTo("RecipeDeleted");
        await Assert.That(read.GetProperty("recipeDeletedAt").GetDateTimeOffset()).IsNotDefault();
        await Assert
            .That(
                read.TryGetProperty("recipeId", out var recipeMember)
                    && recipeMember.ValueKind != JsonValueKind.Null
            )
            .IsFalse();
        await Assert
            .That(read.GetProperty("url").GetString())
            .IsEqualTo(site.UrlOf("/lentil-stew").AbsoluteUri);
    }

    [Test]
    public async Task A_page_with_no_recipe_fails_as_nothing_readable_and_offers_no_draft()
    {
        await using var site = await StandInRecipeSite.StartAsync(
            new Dictionary<string, string> { ["/blog"] = Page("no-recipe") }
        );
        using var browser = NewBrowser();
        await Register(browser, "Sam");
        var household = await HouseholdOf(browser);

        var started = await browser.Post(
            $"/api/households/{household}/imports",
            new { url = site.UrlOf("/blog").AbsoluteUri }
        );
        var importId = (await started.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("id")
            .GetGuid();
        var settled = await Settled(browser, household, importId);

        await Assert.That(settled.GetProperty("state").GetString()).IsEqualTo("Failed");
        var failure = settled.GetProperty("failure");
        await Assert.That(failure.GetProperty("code").GetString()).IsEqualTo("NothingReadable");
        await Assert.That(failure.GetProperty("message").GetString()).IsNotEmpty();
        await Assert
            .That(settled.GetProperty("snapshot").ValueKind)
            .IsEqualTo(JsonValueKind.Object);
        await Assert
            .That(
                settled.TryGetProperty("draft", out var draft)
                    && draft.ValueKind != JsonValueKind.Null
            )
            .IsFalse();
    }

    [Test]
    public async Task A_page_with_no_recipe_data_is_drafted_from_its_text_by_the_model_marked_and_saved_only_after_the_member_confirms()
    {
        const string flatbreads = "Sunday Flatbreads Integration";
        System.Model.Answer(
            "PageGapsAnswer",
            flatbreads,
            $$"""{"title":"{{flatbreads}}","ingredients":["– 2 cups plain flour","1 tsp fine salt"],"steps":["Mix and knead.","Cook in a hot pan."]}"""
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
    public async Task An_address_that_is_not_http_or_https_is_refused_and_nothing_is_recorded()
    {
        using var browser = NewBrowser();
        await Register(browser, "Sam");
        var household = await HouseholdOf(browser);

        var started = await browser.Post(
            $"/api/households/{household}/imports",
            new { url = "ftp://recipes.example/pie" }
        );

        await AssertProblem(started, HttpStatusCode.BadRequest, "import-url-invalid");
    }

    [Test]
    public async Task Another_household_does_not_find_the_import()
    {
        using var samsBrowser = NewBrowser();
        using var alexsBrowser = NewBrowser();
        await Register(samsBrowser, "Sam");
        await Register(alexsBrowser, "Alex");
        var samsHousehold = await HouseholdOf(samsBrowser);
        var alexsHousehold = await HouseholdOf(alexsBrowser);
        var started = await samsBrowser.Post(
            $"/api/households/{samsHousehold}/imports",
            new { url = "http://169.254.169.254/recipe" }
        );
        var importId = (await started.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("id")
            .GetGuid();

        var throughSams = await alexsBrowser.Get(
            $"/api/households/{samsHousehold}/imports/{importId}"
        );
        var throughOwn = await alexsBrowser.Get(
            $"/api/households/{alexsHousehold}/imports/{importId}"
        );

        await AssertProblem(throughSams, HttpStatusCode.NotFound, "no-such-household");
        await AssertProblem(throughOwn, HttpStatusCode.NotFound, "no-such-import");
    }

    [Test]
    public async Task Importing_a_page_again_reports_the_recipe_saved_from_it_whatever_the_tracking_and_only_to_its_own_household()
    {
        await using var site = await StandInRecipeSite.StartAsync(
            new Dictionary<string, string> { ["/lentil-stew"] = Page("lentil-stew") }
        );
        using var browser = NewBrowser();
        using var otherBrowser = NewBrowser();
        await Register(browser, "Sam");
        await Register(otherBrowser, "Alex");
        var household = await HouseholdOf(browser);
        var otherHousehold = await HouseholdOf(otherBrowser);
        var first = await Imported(browser, household, site.UrlOf("/lentil-stew").AbsoluteUri);
        await Assert.That(first.GetProperty("duplicates").GetArrayLength()).IsEqualTo(0);
        var saved = await browser.Post(
            $"/api/households/{household}/recipes",
            new
            {
                title = "My stew",
                importId = first.GetProperty("id").GetGuid(),
                ingredientGroups = new[]
                {
                    new
                    {
                        name = (string?)null,
                        lines = new[] { new { text = "2 onions", food = "onions" } },
                    },
                },
                stepGroups = new[]
                {
                    new { name = (string?)null, steps = new[] { new { text = "Stew." } } },
                },
            }
        );
        var recipeId = (await saved.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("id")
            .GetGuid();

        var again = await Imported(
            browser,
            household,
            site.UrlOf("/lentil-stew").AbsoluteUri + "?utm_source=news&fbclid=abc#top"
        );
        var elsewhere = await Imported(
            otherBrowser,
            otherHousehold,
            site.UrlOf("/lentil-stew").AbsoluteUri
        );

        await Assert.That(again.GetProperty("state").GetString()).IsEqualTo("Drafted");
        var duplicate = again.GetProperty("duplicates").EnumerateArray().Single();
        await Assert.That(duplicate.GetProperty("recipeId").GetGuid()).IsEqualTo(recipeId);
        await Assert.That(duplicate.GetProperty("title").GetString()).IsEqualTo("My stew");
        await Assert.That(duplicate.GetProperty("reason").GetString()).IsEqualTo("SameSource");
        await Assert.That(elsewhere.GetProperty("duplicates").GetArrayLength()).IsEqualTo(0);
        var anyway = await browser.Post(
            $"/api/households/{household}/recipes",
            new { title = "My stew again", importId = again.GetProperty("id").GetGuid() }
        );
        await Assert.That(anyway.StatusCode).IsEqualTo(HttpStatusCode.Created);
    }

    [Test]
    public async Task A_recipe_with_the_same_title_and_foods_but_no_common_page_is_reported_as_similar_content()
    {
        await using var site = await StandInRecipeSite.StartAsync(
            new Dictionary<string, string> { ["/lentil-stew"] = Page("lentil-stew") }
        );
        using var browser = NewBrowser();
        using var otherBrowser = NewBrowser();
        await Register(browser, "Sam");
        await Register(otherBrowser, "Alex");
        var household = await HouseholdOf(browser);
        var otherHousehold = await HouseholdOf(otherBrowser);
        var first = await Imported(browser, household, site.UrlOf("/lentil-stew").AbsoluteUri);
        var foods = first
            .GetProperty("draft")
            .GetProperty("ingredientGroups")
            .EnumerateArray()
            .SelectMany(group => group.GetProperty("lines").EnumerateArray())
            .Select(line => line.GetProperty("food").GetString()!)
            .ToList();
        var own = await browser.Post(
            $"/api/households/{household}/recipes",
            new
            {
                title = "Smoky lentil and tomato stew",
                ingredientGroups = new[]
                {
                    new
                    {
                        name = (string?)null,
                        lines = foods.Select(food => new { text = food, food }).ToArray(),
                    },
                },
            }
        );
        var recipeId = (await own.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("id")
            .GetGuid();

        var again = await Imported(browser, household, site.UrlOf("/lentil-stew").AbsoluteUri);
        var elsewhere = await Imported(
            otherBrowser,
            otherHousehold,
            site.UrlOf("/lentil-stew").AbsoluteUri
        );

        var duplicate = again.GetProperty("duplicates").EnumerateArray().Single();
        await Assert.That(duplicate.GetProperty("recipeId").GetGuid()).IsEqualTo(recipeId);
        await Assert.That(duplicate.GetProperty("reason").GetString()).IsEqualTo("SimilarContent");
        await Assert.That(elsewhere.GetProperty("duplicates").GetArrayLength()).IsEqualTo(0);
    }

    [Test]
    public async Task A_signed_out_request_for_imports_is_refused()
    {
        using var browser = NewBrowser();

        var start = await browser.Post(
            $"/api/households/{Guid.NewGuid()}/imports",
            new { url = "https://recipes.example/pie" }
        );
        var read = await browser.Get($"/api/households/{Guid.NewGuid()}/imports/{Guid.NewGuid()}");

        await Assert.That(start.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(read.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task A_page_whose_recipe_plugin_groups_the_ingredients_gives_a_draft_with_those_groups()
    {
        await using var site = await StandInRecipeSite.StartAsync(
            new Dictionary<string, string> { ["/lentil-stew"] = Page("lentil-stew-wprm") }
        );
        using var browser = NewBrowser();
        await Register(browser, "Sam");
        var household = await HouseholdOf(browser);

        var started = await browser.Post(
            $"/api/households/{household}/imports",
            new { url = site.UrlOf("/lentil-stew").AbsoluteUri }
        );
        var importId = (await started.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("id")
            .GetGuid();
        var settled = await Settled(browser, household, importId);

        await Assert.That(settled.GetProperty("state").GetString()).IsEqualTo("Drafted");
        var groups = settled.GetProperty("draft").GetProperty("ingredientGroups");
        await Assert
            .That(groups.EnumerateArray().Select(g => g.GetProperty("name").GetString()!))
            .IsEquivalentTo(["The lentils", "The base", "The broth"], CollectionOrdering.Matching);
        await Assert
            .That(groups.EnumerateArray().Select(g => g.GetProperty("lines").GetArrayLength()))
            .IsEquivalentTo([1, 4, 3], CollectionOrdering.Matching);
        await Assert
            .That(groups[0].GetProperty("lines")[0].GetProperty("text").GetString())
            .IsEqualTo("1½ cups brown lentils (rinsed)");
    }

    [Test]
    public async Task Pasted_text_is_kept_and_read_into_a_draft_with_no_page_fetch_and_saves_with_pasted_text_provenance()
    {
        using var browser = NewBrowser();
        await Register(browser, "Sam");
        var household = await HouseholdOf(browser);
        const string text =
            "Smoky Lentil Stew\r\n\r\nIngredients\r\n1½ cups brown lentils, rinsed\r\n2 tbsp olive oil\r\n\r\nMethod\r\n1. Heat the oil.\r\n2. Simmer the lentils.";

        var both = await browser.Post(
            $"/api/households/{household}/imports",
            new { url = "https://recipes.example/x", text }
        );
        var blank = await browser.Post($"/api/households/{household}/imports", new { text = "  " });
        var started = await browser.Post($"/api/households/{household}/imports", new { text });
        var queued = await started.Content.ReadFromJsonAsync<JsonElement>();
        var importId = queued.GetProperty("id").GetGuid();
        var settled = await Settled(browser, household, importId);

        await AssertProblem(both, HttpStatusCode.BadRequest, "import-source-ambiguous");
        await AssertProblem(blank, HttpStatusCode.BadRequest, "import-text-invalid");
        await Assert.That(started.StatusCode).IsEqualTo(HttpStatusCode.Accepted);
        await Assert.That(settled.GetProperty("state").GetString()).IsEqualTo("Drafted");
        await Assert.That(settled.GetProperty("kind").GetString()).IsEqualTo("Text");
        await Assert
            .That(settled.GetProperty("text").GetString())
            .IsEqualTo(text.Replace("\r\n", "\n"));
        await Assert
            .That(settled.GetProperty("snapshot").GetProperty("contentType").GetString())
            .IsEqualTo("text/plain");
        var draft = settled.GetProperty("draft");
        await Assert.That(draft.GetProperty("title").GetString()).IsEqualTo("Smoky Lentil Stew");
        await Assert.That(draft.GetProperty("method").GetString()).IsEqualTo("PastedText");
        await Assert
            .That(draft.GetProperty("ingredientGroups")[0].GetProperty("lines").GetArrayLength())
            .IsEqualTo(2);
        await Assert
            .That(draft.GetProperty("stepGroups")[0].GetProperty("steps").GetArrayLength())
            .IsEqualTo(2);

        var created = await browser.Post(
            $"/api/households/{household}/recipes",
            new { title = "Smoky Lentil Stew", importId }
        );
        var recipe = await created.Content.ReadFromJsonAsync<JsonElement>();
        var provenance = (
            await (
                await browser.Get(
                    $"/api/households/{household}/recipes/{recipe.GetProperty("id").GetGuid()}"
                )
            ).Content.ReadFromJsonAsync<JsonElement>()
        ).GetProperty("provenance");

        await Assert.That(created.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(provenance.GetProperty("kind").GetString()).IsEqualTo("Text");
        await Assert.That(provenance.GetProperty("method").GetString()).IsEqualTo("PastedText");
        await Assert
            .That(provenance.GetProperty("sourceUrl").ValueKind)
            .IsEqualTo(JsonValueKind.Null);

        var deleted = await browser.Delete(
            $"/api/households/{household}/recipes/{recipe.GetProperty("id").GetGuid()}"
        );
        await Assert.That(deleted.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task Pasted_text_with_several_recipes_waits_for_a_choice_makes_an_import_for_each_chosen_one_lists_them_and_can_be_discarded()
    {
        using var browser = NewBrowser();
        await Register(browser, "Sam");
        var household = await HouseholdOf(browser);
        var imports = $"/api/households/{household}/imports";
        static string Recipe(string title) =>
            $"{title}\nIngredients\n2 cups flour\n1 tbsp salt\n3 eggs\nMethod\n1. Mix.\n2. Bake.";
        var text = $"{Recipe("Lentil Soup")}\n{Recipe("Pear Tart")}\n{Recipe("Beet Salad")}";

        var started = await browser.Post(imports, new { text });
        var waiting = await started.Content.ReadFromJsonAsync<JsonElement>();
        var parentId = waiting.GetProperty("id").GetGuid();
        var read = await (
            await browser.Get($"{imports}/{parentId}")
        ).Content.ReadFromJsonAsync<JsonElement>();
        var none = await browser.Post(
            $"{imports}/{parentId}/choices",
            new { indexes = Array.Empty<int>() }
        );
        var chosen = await browser.Post(
            $"{imports}/{parentId}/choices",
            new { indexes = new[] { 1, 2 } }
        );
        var again = await browser.Post(
            $"{imports}/{parentId}/choices",
            new { indexes = new[] { 1 } }
        );
        var children = (await chosen.Content.ReadFromJsonAsync<JsonElement>())
            .EnumerateArray()
            .ToList();
        var repeated = (await again.Content.ReadFromJsonAsync<JsonElement>())
            .EnumerateArray()
            .Single();
        var drafted = await Settled(browser, household, children[0].GetProperty("id").GetGuid());
        await Settled(browser, household, children[1].GetProperty("id").GetGuid());
        var queue = await (await browser.Get(imports)).Content.ReadFromJsonAsync<JsonElement>();

        await Assert.That(started.StatusCode).IsEqualTo(HttpStatusCode.Accepted);
        await Assert.That(waiting.GetProperty("state").GetString()).IsEqualTo("NeedsChoice");
        await Assert.That(read.GetProperty("found").GetArrayLength()).IsEqualTo(3);
        await AssertProblem(none, HttpStatusCode.BadRequest, "import-choice-invalid");
        await Assert.That(chosen.StatusCode).IsEqualTo(HttpStatusCode.Accepted);
        await Assert
            .That(repeated.GetProperty("id").GetGuid())
            .IsEqualTo(children[0].GetProperty("id").GetGuid());
        await Assert.That(drafted.GetProperty("state").GetString()).IsEqualTo("Drafted");
        await Assert
            .That(drafted.GetProperty("draft").GetProperty("title").GetString())
            .IsEqualTo("Pear Tart");
        await Assert.That(drafted.GetProperty("parentId").GetGuid()).IsEqualTo(parentId);
        await Assert.That(queue.GetArrayLength()).IsEqualTo(3);

        var saved = await browser.Post(
            $"/api/households/{household}/recipes",
            new { title = "Pear Tart", importId = children[0].GetProperty("id").GetGuid() }
        );
        var discardSaved = await browser.Delete(
            $"{imports}/{children[0].GetProperty("id").GetGuid()}"
        );
        var discarded = await browser.Delete($"{imports}/{parentId}");
        var after = await (await browser.Get(imports)).Content.ReadFromJsonAsync<JsonElement>();

        await Assert.That(saved.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await AssertProblem(discardSaved, HttpStatusCode.Conflict, "import-already-saved");
        await Assert.That(discarded.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(after.GetArrayLength()).IsEqualTo(1);
    }

    private static MultipartFormDataContent Upload(byte[] content, string name, string type)
    {
        var file = new ByteArrayContent(content);
        file.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(type);
        return new MultipartFormDataContent { { file, "file", name } };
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
    public async Task An_uploaded_scan_fails_with_no_text_layer_and_a_file_needs_the_request_header()
    {
        using var browser = NewBrowser();
        await Register(browser, "Sam");
        var household = await HouseholdOf(browser);
        var path = $"/api/households/{household}/imports/files";

        var started = await browser.Post(
            path,
            Upload(DocumentFixtures.ScannedPdf(), "scan.pdf", "application/pdf")
        );
        var importId = (await started.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("id")
            .GetGuid();
        var settled = await Settled(browser, household, importId);
        var headerless = await browser.Post(
            path,
            Upload(DocumentFixtures.StewPdf(), "stew.pdf", "application/pdf"),
            withRequestHeader: false
        );

        await Assert.That(settled.GetProperty("state").GetString()).IsEqualTo("Failed");
        await Assert
            .That(settled.GetProperty("failure").GetProperty("code").GetString())
            .IsEqualTo("NoTextLayer");
        await Assert.That(headerless.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task An_uploaded_photo_is_read_by_the_model_into_a_draft_that_needs_confirming_and_saves_naming_the_model()
    {
        System.Model.Answer(
            "PageGapsAnswer",
            "The attached pages are one recipe",
            """{"title":"Photographed Soup","ingredients":["2 cups stock","1 onion, diced"],"steps":["Simmer the stock.","Add the onion."]}"""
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

    [Test]
    public async Task A_photo_that_is_not_a_picture_is_refused_and_a_heic_is_accepted()
    {
        using var browser = NewBrowser();
        await Register(browser, "Sam");
        var household = await HouseholdOf(browser);
        var path = $"/api/households/{household}/imports/files";

        var notAnImage = await browser.Post(
            path,
            Upload("GIF89a not a recipe"u8.ToArray(), "card.jpg", "image/jpeg")
        );
        var heic = await browser.Post(
            path,
            Upload(ImageFixtures.Read("heic-landscape.heic"), "card.heic", "image/heic")
        );

        await AssertProblem(notAnImage, HttpStatusCode.BadRequest, "import-file-invalid");
        await Assert.That(heic.StatusCode).IsEqualTo(HttpStatusCode.Accepted);
    }

    private static async Task<Guid> SavedImport(Browser browser, Guid household, Uri page)
    {
        var started = await browser.Post(
            $"/api/households/{household}/imports",
            new { url = page.AbsoluteUri }
        );
        var importId = (await started.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("id")
            .GetGuid();
        await Settled(browser, household, importId);
        var created = await browser.Post(
            $"/api/households/{household}/recipes",
            new { title = "Stew", importId }
        );
        await Assert.That(created.StatusCode).IsEqualTo(HttpStatusCode.Created);
        return importId;
    }

    private async Task<BlobId> SnapshotOf(Guid importId)
    {
        await using var admin = await Databases.Open(System, Databases.AdminResource);
        return new BlobId(
            await Databases.Scalar<Guid>(
                admin,
                "SELECT \"SnapshotBlobId\" FROM \"Imports\" WHERE \"Id\" = @id",
                ("id", importId)
            )
        );
    }

    private static string Page(string name) =>
        File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "fixtures", "recipe-pages", $"{name}.html")
        );

    private static async Task<JsonElement> Imported(Browser browser, Guid household, string url)
    {
        var started = await browser.Post($"/api/households/{household}/imports", new { url });
        var importId = (await started.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("id")
            .GetGuid();
        return await Settled(browser, household, importId);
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
