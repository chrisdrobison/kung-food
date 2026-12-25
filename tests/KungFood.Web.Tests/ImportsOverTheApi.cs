using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentResults;
using KungFood.Application.Households;
using KungFood.Application.Imports;
using KungFood.Domain.Blobs;
using KungFood.Domain.Imports;
using TUnit.Assertions.Enums;
using static KungFood.Web.Tests.ImportApiFixtures;

namespace KungFood.Web.Tests;

/// <summary>
/// The import endpoints and nothing behind them: each answer a handler can give is stubbed at the bus (EdgeOnlySite). What an import does
/// is tested on Postgres, in KungFood.Integration.Tests/Imports; the shape of a read import is in ImportReadsOverTheApi.
/// </summary>
public class ImportsOverTheApi
{
    private static readonly string ImportPath = $"{Root}/{ImportId}";

    [Test]
    public async Task Starting_an_import_from_an_address_is_a_202_at_the_import_with_it_queued_and_the_address_reaching_the_command()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<StartImport>(c =>
                c.Caller.HouseholdId == Household
                && c.Caller.AccountId == Sam
                && c.Url == "https://recipes.example/pie"
                && c.Text is null
            )
            .RespondWith(Result.Ok(CreateQueuedImport()));

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync(Root, new { url = "https://recipes.example/pie" });

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Accepted);
        await Assert.That(response.Headers.Location!.AbsolutePath).IsEqualTo(ImportPath);
        var detail = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(detail.GetRawText())
            .IsEqualTo(
                $$"""{"id":"{{ImportId}}","url":"https://recipes.example/pie","state":"Queued","startedBy":"{{Sam}}","startedAt":"2026-12-09T12:00:00+00:00","failure":null,"snapshot":null,"draft":null,"duplicates":[],"recipeId":null,"recipeDeletedAt":null,"kind":"Url","text":null,"fileName":null,"sourcePictures":0}"""
            );
    }

    [Test]
    public async Task Starting_an_import_from_pasted_text_is_a_202_at_the_import_with_it_fetched_and_no_address_and_the_text_reaching_the_command()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var pasted = CreateQueuedImport() with
        {
            SourceUrl = null,
            Status = ImportStatus.Fetched,
            Kind = ImportSourceKind.Text,
            Snapshot = CreatePageSnapshot(contentType: "text/plain", charset: "utf-8"),
        };
        site.Bus.WhenInvokedMessageOf<StartImport>(c =>
                c.Caller.HouseholdId == Household && c.Url is null && c.Text == "Pie\nBake."
            )
            .RespondWith(Result.Ok(pasted));

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync(Root, new { text = "Pie\nBake." });

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Accepted);
        await Assert.That(response.Headers.Location!.AbsolutePath).IsEqualTo(ImportPath);
        var detail = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(detail.GetProperty("url").ValueKind).IsEqualTo(JsonValueKind.Null);
        await Assert.That(detail.GetProperty("state").GetString()).IsEqualTo("Fetched");
        await Assert.That(detail.GetProperty("kind").GetString()).IsEqualTo("Text");
        await Assert.That(detail.GetProperty("text").ValueKind).IsEqualTo(JsonValueKind.Null);
    }

    [Test]
    [Arguments("https://recipes.example/pie", null)]
    [Arguments(null, "Pie")]
    [Arguments("https://recipes.example/pie", "Pie")]
    [Arguments(null, null)]
    [Arguments("", "  \r\n ")]
    public async Task The_body_reaches_the_command_as_sent_and_a_member_it_leaves_out_is_null(
        string? url,
        string? text
    )
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var got = new List<StartImport>();
        site.Bus.WhenInvokedMessageOf<StartImport>(c =>
            {
                got.Add(c);
                return true;
            })
            .RespondWith(Result.Fail<Import>(new ImportUrlInvalid()));

        await site.CreateClient(Sam).PostAsJsonAsync(Root, new { url, text });
        await site.CreateClient(Sam)
            .PostAsync(
                Root,
                new StringContent("{}", MediaTypeHeaderValue.Parse("application/json"))
            );

        await Assert.That(got.Count).IsEqualTo(2);
        await Assert.That((got[0].Url, got[0].Text)).IsEqualTo((url, text));
        await Assert.That((got[1].Url, got[1].Text)).IsEqualTo(((string?)null, (string?)null));
    }

    [Test]
    public async Task Reading_an_import_is_a_200_of_the_import_and_asks_for_that_import_of_that_household()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<GetImport>(q =>
                q.Caller.HouseholdId == Household && q.ImportId == ImportId
            )
            .RespondWith(Result.Ok(CreateQueuedImport()));

        var response = await site.CreateClient(Sam).GetAsync(ImportPath);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var detail = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(detail.GetProperty("id").GetGuid()).IsEqualTo(ImportId);
        await Assert.That(detail.GetProperty("state").GetString()).IsEqualTo("Queued");
    }

    [Test]
    public async Task The_preview_of_an_imports_photo_is_streamed_as_webp_with_a_year_of_private_caching_and_no_sniffing()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var bytes = new byte[] { 0x52, 0x49, 0x46, 0x46, 1, 2, 3 };
        site.Bus.WhenInvokedMessageOf<GetImportImage>(q =>
                q.Caller.HouseholdId == Household && q.ImportId == ImportId
            )
            .RespondWith(Result.Ok(new Blob(bytes, "image/webp")));

        var response = await site.CreateClient(Sam).GetAsync($"{ImportPath}/image?v=abc");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(response.Content.Headers.ContentType?.MediaType).IsEqualTo("image/webp");
        await Assert
            .That(await response.Content.ReadAsByteArrayAsync())
            .IsEquivalentTo(bytes, CollectionOrdering.Matching);
        var cache = response.Headers.CacheControl!;
        await Assert.That(cache.Private).IsTrue();
        await Assert.That(cache.MaxAge).IsEqualTo(TimeSpan.FromDays(365));
        await Assert.That(cache.Extensions.Any(e => e.Name == "immutable")).IsTrue();
        await Assert
            .That(response.Headers.GetValues("X-Content-Type-Options").Single())
            .IsEqualTo("nosniff");
    }

    [Test]
    public async Task A_picture_an_import_was_read_from_is_streamed_as_jpeg_with_a_year_of_private_caching_and_no_sniffing()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var bytes = new byte[] { 0xFF, 0xD8, 0xFF, 1, 2, 3 };
        site.Bus.WhenInvokedMessageOf<GetImportSourcePicture>(q =>
                q.Caller.HouseholdId == Household && q.ImportId == ImportId && q.Index == 1
            )
            .RespondWith(Result.Ok(new Blob(bytes, "image/jpeg")));

        var response = await site.CreateClient(Sam).GetAsync($"{ImportPath}/source-pictures/1");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(response.Content.Headers.ContentType?.MediaType).IsEqualTo("image/jpeg");
        await Assert
            .That(await response.Content.ReadAsByteArrayAsync())
            .IsEquivalentTo(bytes, CollectionOrdering.Matching);
        var cache = response.Headers.CacheControl!;
        await Assert.That(cache.Private).IsTrue();
        await Assert.That(cache.MaxAge).IsEqualTo(TimeSpan.FromDays(365));
        await Assert.That(cache.Extensions.Any(e => e.Name == "immutable")).IsTrue();
        await Assert
            .That(response.Headers.GetValues("X-Content-Type-Options").Single())
            .IsEqualTo("nosniff");
    }

    [Test]
    public async Task Listing_the_imports_is_a_200_of_each_with_its_kind_state_name_failure_and_place_in_its_document()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var failed = CreateQueuedImport() with
        {
            Status = ImportStatus.Failed,
            Failure = ImportFailure.TooLarge,
        };
        var chosen = CreateQueuedImport() with
        {
            Id = Guid.NewGuid(),
            SourceUrl = null,
            Kind = ImportSourceKind.File,
            FileName = "book.pdf",
            ParentId = ImportId,
            PartIndex = 2,
            PartTitle = "Soup",
        };
        var saved = CreateQueuedImport() with
        {
            Id = Guid.NewGuid(),
            SourceUrl = null,
            Kind = ImportSourceKind.Text,
            Status = ImportStatus.Saved,
            RecipeId = Guid.NewGuid(),
        };
        var drafted = CreateDraftedImport(ImportDraft.From(Pie)!) with { Id = Guid.NewGuid() };
        var waiting = CreateQueuedImport() with
        {
            Id = Guid.NewGuid(),
            SourceUrl = null,
            Kind = ImportSourceKind.File,
            FileName = "all.pdf",
            Status = ImportStatus.NeedsChoice,
            FoundCount = 3,
            ChosenCount = 1,
        };
        site.Bus.WhenInvokedMessageOf<ListImports>(q => q.Caller.HouseholdId == Household)
            .RespondWith((IReadOnlyList<Import>)[failed, chosen, saved, drafted, waiting]);

        var response = await site.CreateClient(Sam).GetAsync(Root);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var items = (await response.Content.ReadFromJsonAsync<JsonElement>())
            .EnumerateArray()
            .Select(item => item.GetRawText())
            .ToList();
        await Assert
            .That(items)
            .IsEquivalentTo(
                [
                    $$"""{"id":"{{ImportId}}","kind":"Url","state":"Failed","name":"https://recipes.example/pie","startedAt":"2026-12-09T12:00:00+00:00","failure":{"code":"TooLarge","message":"The page is larger than the size limit."},"parentId":null,"partIndex":null,"recipeId":null,"fileName":null,"linesToCheck":null,"recipesFound":null,"recipesLeft":null}""",
                    $$"""{"id":"{{chosen.Id}}","kind":"File","state":"Queued","name":"Soup","startedAt":"2026-12-09T12:00:00+00:00","failure":null,"parentId":"{{ImportId}}","partIndex":2,"recipeId":null,"fileName":"book.pdf","linesToCheck":null,"recipesFound":null,"recipesLeft":null}""",
                    $$"""{"id":"{{saved.Id}}","kind":"Text","state":"Saved","name":"Pasted text","startedAt":"2026-12-09T12:00:00+00:00","failure":null,"parentId":null,"partIndex":null,"recipeId":"{{saved.RecipeId}}","fileName":null,"linesToCheck":null,"recipesFound":null,"recipesLeft":null}""",
                    $$"""{"id":"{{drafted.Id}}","kind":"Url","state":"Drafted","name":"Apple Pie","startedAt":"2026-12-09T12:00:00+00:00","failure":null,"parentId":null,"partIndex":null,"recipeId":null,"fileName":null,"linesToCheck":1,"recipesFound":null,"recipesLeft":null}""",
                    $$"""{"id":"{{waiting.Id}}","kind":"File","state":"NeedsChoice","name":"all.pdf","startedAt":"2026-12-09T12:00:00+00:00","failure":null,"parentId":null,"partIndex":null,"recipeId":null,"fileName":"all.pdf","linesToCheck":null,"recipesFound":3,"recipesLeft":2}""",
                ],
                CollectionOrdering.Matching
            );
    }

    [Test]
    public async Task Listing_the_imports_of_a_household_with_none_is_a_200_of_an_empty_list()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<ListImports>().RespondWith((IReadOnlyList<Import>)[]);

        var response = await site.CreateClient(Sam).GetAsync(Root);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(await response.Content.ReadAsStringAsync()).IsEqualTo("[]");
    }

    [Test]
    public async Task Choosing_recipes_is_a_202_of_the_imports_made_in_the_order_asked_and_the_places_reach_the_command_as_sent()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var second = CreateQueuedImport() with
        {
            Id = Guid.NewGuid(),
            SourceUrl = null,
            Kind = ImportSourceKind.Text,
            ParentId = ImportId,
            PartIndex = 2,
        };
        var first = second with { Id = Guid.NewGuid(), PartIndex = 0 };
        site.Bus.WhenInvokedMessageOf<ChooseRecipes>(c =>
                c.Caller.HouseholdId == Household
                && c.ImportId == ImportId
                && c.Indexes.SequenceEqual(new[] { 2, 0 })
                && !c.Whole
            )
            .RespondWith(Result.Ok<IReadOnlyList<Import>>([second, first]));

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync($"{ImportPath}/choices", new { indexes = new[] { 2, 0 } });

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Accepted);
        var made = (await response.Content.ReadFromJsonAsync<JsonElement>())
            .EnumerateArray()
            .ToList();
        await Assert
            .That(made.Select(m => m.GetProperty("id").GetGuid()))
            .IsEquivalentTo([second.Id, first.Id], CollectionOrdering.Matching);
        await Assert
            .That(made.Select(m => m.GetProperty("partIndex").GetInt32()))
            .IsEquivalentTo([2, 0], CollectionOrdering.Matching);
        await Assert.That(made.All(m => m.GetProperty("parentId").GetGuid() == ImportId)).IsTrue();
        await Assert.That(made.All(m => m.GetProperty("state").GetString() == "Queued")).IsTrue();
    }

    [Test]
    [Arguments("""{"whole":true}""", true)]
    [Arguments("""{"indexes":null,"whole":false}""", false)]
    [Arguments("{}", false)]
    public async Task Choosing_with_no_places_reaches_the_command_as_none_and_whole_as_sent(
        string body,
        bool whole
    )
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var got = new List<ChooseRecipes>();
        site.Bus.WhenInvokedMessageOf<ChooseRecipes>(c =>
            {
                got.Add(c);
                return true;
            })
            .RespondWith(Result.Ok<IReadOnlyList<Import>>([]));

        var response = await site.CreateClient(Sam)
            .PostAsync(
                $"{ImportPath}/choices",
                new StringContent(body, MediaTypeHeaderValue.Parse("application/json"))
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Accepted);
        await Assert.That(await response.Content.ReadAsStringAsync()).IsEqualTo("[]");
        await Assert.That(got.Single().Indexes).IsEmpty();
        await Assert.That(got.Single().Whole).IsEqualTo(whole);
    }

    [Test]
    public async Task Discarding_an_import_is_a_204_with_no_body()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<DiscardImport>(c =>
                c.Caller.HouseholdId == Household && c.ImportId == ImportId
            )
            .RespondWith(Result.Ok());

        var response = await site.CreateClient(Sam).DeleteAsync(ImportPath);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(await response.Content.ReadAsStringAsync()).IsEmpty();
    }

    [Test]
    public async Task Having_a_model_read_an_import_again_is_a_204_with_no_body()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<ReadImportWithAi>(c =>
                c.Caller.HouseholdId == Household && c.ImportId == ImportId
            )
            .RespondWith(Result.Ok());

        var response = await site.CreateClient(Sam).PostAsync($"{ImportPath}/ai-reading", null);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(await response.Content.ReadAsStringAsync()).IsEmpty();
    }

    [Test]
    [Arguments(
        "StartImport",
        "import-url-invalid",
        400,
        "Give the full address of a web page, starting with http:// or https://, with no user name or password."
    )]
    [Arguments(
        "StartImport",
        "import-text-invalid",
        400,
        "Paste the recipe's text: it cannot be blank or longer than 100,000 characters."
    )]
    [Arguments(
        "StartImport",
        "import-source-ambiguous",
        400,
        "Give a web address or pasted text to import, not both."
    )]
    [Arguments(
        "GetImport",
        "no-such-import",
        404,
        "There is no import with that id in this household."
    )]
    [Arguments(
        "GetImportImage",
        "no-such-import",
        404,
        "There is no import with that id in this household."
    )]
    [Arguments("GetImportImage", "no-such-import-image", 404, "The import holds no copied photo.")]
    [Arguments(
        "GetImportSourcePicture",
        "no-such-import",
        404,
        "There is no import with that id in this household."
    )]
    [Arguments(
        "GetImportSourcePicture",
        "no-such-import-source-picture",
        404,
        "The import has no such picture to show."
    )]
    [Arguments(
        "ChooseImportRecipes",
        "import-choice-invalid",
        400,
        "Choose at least one of the recipes found, each at most once."
    )]
    [Arguments(
        "ChooseImportRecipes",
        "import-has-no-choice",
        409,
        "This import is not waiting for a choice of recipes."
    )]
    [Arguments(
        "ChooseImportRecipes",
        "no-such-import",
        404,
        "There is no import with that id in this household."
    )]
    [Arguments(
        "DiscardImport",
        "import-already-saved",
        409,
        "A recipe was already saved from this import. Change or delete the recipe instead."
    )]
    [Arguments(
        "DiscardImport",
        "import-not-discardable",
        409,
        "Only an import that is waiting for a choice, waiting for review or failed can be discarded."
    )]
    [Arguments(
        "DiscardImport",
        "no-such-import",
        404,
        "There is no import with that id in this household."
    )]
    [Arguments(
        "ReadImportWithAi",
        "import-has-no-draft",
        409,
        "This import has no draft to read again."
    )]
    [Arguments(
        "ReadImportWithAi",
        "import-has-no-text",
        409,
        "This import has no text for AI to read."
    )]
    [Arguments(
        "ReadImportWithAi",
        "model-unavailable",
        503,
        "No model is available right now. Everything that does not need one still works."
    )]
    public async Task Each_refusal_is_its_problem_with_its_status_and_its_sentence(
        string endpoint,
        string slug,
        int status,
        string detail
    )
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        Answer(site, endpoint, CreateRefusal(slug));

        var response = await site.CreateClient(Sam).SendAsync(BuildRequest(endpoint));

        var problem = await AssertProblem(response, status, slug);
        await Assert.That(problem.GetProperty("detail").GetString()).IsEqualTo(detail);
    }

    [Test]
    [MethodDataSource(nameof(ListEndpoints))]
    public async Task Every_import_endpoint_refuses_a_signed_out_request(string endpoint)
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);

        var response = await site.CreateClient().SendAsync(BuildRequest(endpoint));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(site.Bus.Invoked).IsEmpty();
    }

    [Test]
    [MethodDataSource(nameof(ListEndpoints))]
    public async Task Every_import_endpoint_answers_an_account_that_is_not_a_member_as_no_such_household_and_asks_only_who_the_caller_is(
        string endpoint
    )
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);

        var response = await site.CreateClient(Stranger).SendAsync(BuildRequest(endpoint));

        await AssertProblem(response, 404, "no-such-household");
        await Assert.That(site.Bus.Invoked.Count).IsEqualTo(1);
        await Assert
            .That(((Wolverine.Envelope)site.Bus.Invoked.Single()).Message)
            .IsTypeOf<ResolveCaller>();
    }

    public static IEnumerable<string> ListEndpoints() =>
        [
            "StartImport",
            "StartFileImport",
            "GetImport",
            "GetImportImage",
            "GetImportSourcePicture",
            "ListImports",
            "ChooseImportRecipes",
            "DiscardImport",
            "ReadImportWithAi",
        ];

    internal static HttpRequestMessage BuildRequest(string endpoint)
    {
        var (method, path, body) = endpoint switch
        {
            "StartImport" => (
                HttpMethod.Post,
                Root,
                (HttpContent?)JsonContent.Create(new { url = "https://recipes.example/pie" })
            ),
            "StartFileImport" => (
                HttpMethod.Post,
                $"{Root}/files",
                BuildUploadContent([1, 2, 3], "stew.pdf")
            ),
            "GetImport" => (HttpMethod.Get, ImportPath, null),
            "GetImportImage" => (HttpMethod.Get, $"{ImportPath}/image", null),
            "GetImportSourcePicture" => (HttpMethod.Get, $"{ImportPath}/source-pictures/0", null),
            "ListImports" => (HttpMethod.Get, Root, null),
            "ChooseImportRecipes" => (
                HttpMethod.Post,
                $"{ImportPath}/choices",
                JsonContent.Create(new { indexes = new[] { 0 } })
            ),
            "DiscardImport" => (HttpMethod.Delete, ImportPath, null),
            "ReadImportWithAi" => (HttpMethod.Post, $"{ImportPath}/ai-reading", null),
            _ => throw new ArgumentOutOfRangeException(nameof(endpoint)),
        };
        return new HttpRequestMessage(method, path) { Content = body };
    }

    internal static MultipartFormDataContent BuildUploadContent(byte[] bytes, string name)
    {
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        return new MultipartFormDataContent { { file, "file", name } };
    }

    private static void Answer(EdgeOnlySite site, string endpoint, IError refusal)
    {
        switch (endpoint)
        {
            case "StartImport":
                site.Bus.WhenInvokedMessageOf<StartImport>()
                    .RespondWith(Result.Fail<Import>(refusal));
                break;
            case "GetImport":
                site.Bus.WhenInvokedMessageOf<GetImport>()
                    .RespondWith(Result.Fail<Import>(refusal));
                break;
            case "GetImportImage":
                site.Bus.WhenInvokedMessageOf<GetImportImage>()
                    .RespondWith(Result.Fail<Blob>(refusal));
                break;
            case "GetImportSourcePicture":
                site.Bus.WhenInvokedMessageOf<GetImportSourcePicture>()
                    .RespondWith(Result.Fail<Blob>(refusal));
                break;
            case "ChooseImportRecipes":
                site.Bus.WhenInvokedMessageOf<ChooseRecipes>()
                    .RespondWith(Result.Fail<IReadOnlyList<Import>>(refusal));
                break;
            case "DiscardImport":
                site.Bus.WhenInvokedMessageOf<DiscardImport>().RespondWith(Result.Fail(refusal));
                break;
            case "ReadImportWithAi":
                site.Bus.WhenInvokedMessageOf<ReadImportWithAi>().RespondWith(Result.Fail(refusal));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(endpoint));
        }
    }

    private static IError CreateRefusal(string slug) =>
        slug switch
        {
            "import-url-invalid" => new ImportUrlInvalid(),
            "import-text-invalid" => new ImportTextInvalid(),
            "import-source-ambiguous" => new ImportSourceAmbiguous(),
            "no-such-import" => new NoSuchImport(),
            "no-such-import-image" => new NoSuchImportImage(),
            "no-such-import-source-picture" => new NoSuchImportSourcePicture(),
            "import-choice-invalid" => new ImportChoiceInvalid(),
            "import-has-no-choice" => new ImportHasNoChoice(),
            "import-already-saved" => new ImportAlreadySaved(),
            "import-not-discardable" => new ImportNotDiscardable(),
            "import-has-no-draft" => new ImportHasNoDraft(),
            "import-has-no-text" => new ImportHasNoText(),
            "model-unavailable" => new Application.Models.ModelUnavailable("no provider"),
            _ => throw new ArgumentOutOfRangeException(nameof(slug)),
        };
}
