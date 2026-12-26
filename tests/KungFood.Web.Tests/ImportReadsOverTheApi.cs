using System.Text.Json;
using KungFood.Domain.Blobs;
using KungFood.Domain.Images;
using KungFood.Domain.Imports;
using TUnit.Assertions.Enums;
using static KungFood.Web.Tests.ImportApiFixtures;

namespace KungFood.Web.Tests;

/// <summary>
/// What `GET .../imports/{importId}` puts on the wire for an import in each state and of each kind, from the import the bus answers with.
/// What made the import that way is tested on Postgres, in KungFood.Integration.Tests/Imports.
/// </summary>
public class ImportReadsOverTheApi
{
    private const string Flour =
        """{"text":"1 1/3 cups flour, sifted","quantity":{"numerator":4,"denominator":3},"unit":"cup","food":"flour","note":"sifted","quantityTo":null,"unsure":false,"suggestedByAi":false,"doubtful":false}""";

    private const string Apples =
        """{"text":"2-3 apples","quantity":{"numerator":2,"denominator":1},"unit":null,"food":"apples","note":null,"quantityTo":{"numerator":3,"denominator":1},"unsure":false,"suggestedByAi":false,"doubtful":false}""";

    private const string Unsure =
        """{"text":"???","quantity":null,"unit":null,"food":null,"note":null,"quantityTo":null,"unsure":true,"suggestedByAi":false,"doubtful":false}""";

    [Test]
    public async Task A_drafted_import_carries_its_snapshot_and_its_draft_with_exact_fractions_a_range_and_the_unsure_flag()
    {
        var read = await GetImportJsonAsync(CreateDraftedImport(ImportDraft.From(Pie)!));

        await Assert
            .That(read.GetProperty("snapshot").GetRawText())
            .IsEqualTo(
                """{"finalUrl":"https://recipes.example/pie","fetchedAt":"2026-12-09T12:00:00+00:00","sha256":"ab","contentType":"text/html","sizeBytes":3}"""
            );
        await Assert
            .That(read.GetProperty("draft").GetRawText())
            .IsEqualTo(
                $$"""{"title":"Apple Pie","ingredientGroups":[{"name":null,"lines":[{{Flour}},{{Apples}},{{Unsure}}]}],"stepGroups":[{"name":null,"steps":["Bake."]}],"notes":[],"yield":null,"prepTimeSeconds":900,"cookTimeSeconds":null,"totalTimeSeconds":null,"imageUrl":null,"author":null,"sourceUrl":null,"method":"JsonLd","completeness":{"hasName":true,"hasIngredients":true,"hasSteps":true,"hasImage":false},"aiFilled":{"title":false,"ingredients":false,"steps":false},"needsAiReview":false,"unsplit":false,"parsedYield":null,"prepMinutes":15,"cookMinutes":null,"totalMinutes":null,"suggestedTags":[]}"""
            );
    }

    [Test]
    public async Task A_line_that_was_read_but_looks_wrong_is_doubtful_and_not_unsure()
    {
        var draft = ImportDraft.From(
            Pie with
            {
                Ingredients = ["2 cups flour", "juice of ½ lemon", "???"],
            }
        )!;

        var read = await GetImportJsonAsync(CreateDraftedImport(draft));

        var lines = read.GetProperty("draft")
            .GetProperty("ingredientGroups")[0]
            .GetProperty("lines")
            .EnumerateArray()
            .ToList();
        await Assert
            .That(lines.Select(line => line.GetProperty("doubtful").GetBoolean()))
            .IsEquivalentTo([false, true, false], CollectionOrdering.Matching);
        await Assert.That(lines[1].GetProperty("unsure").GetBoolean()).IsFalse();
        await Assert.That(lines[1].GetProperty("food").GetString()).IsEqualTo("juice of ½ lemon");
    }

    [Test]
    public async Task The_duplicates_of_a_drafted_import_are_listed_by_recipe_title_and_reason_and_are_empty_when_saved()
    {
        var existing = Guid.NewGuid();
        var draft = ImportDraft.From(Pie)! with
        {
            Duplicates =
            [
                new ImportDuplicate(existing, "Apple Pie", DuplicateReason.SameSource),
                new ImportDuplicate(Guid.NewGuid(), "Apple Tart", DuplicateReason.SimilarContent),
            ],
        };

        var drafted = await GetImportJsonAsync(CreateDraftedImport(draft));
        var saved = await GetImportJsonAsync(
            CreateDraftedImport(draft) with
            {
                Status = ImportStatus.Saved,
                RecipeId = Guid.NewGuid(),
            }
        );

        var duplicates = drafted.GetProperty("duplicates").EnumerateArray().ToList();
        await Assert
            .That(duplicates[0].GetRawText())
            .IsEqualTo(
                $$"""{"recipeId":"{{existing}}","title":"Apple Pie","reason":"SameSource"}"""
            );
        await Assert.That(duplicates.Count).IsEqualTo(2);
        await Assert
            .That(duplicates[1].GetProperty("reason").GetString())
            .IsEqualTo("SimilarContent");
        await Assert.That(duplicates[1].GetProperty("title").GetString()).IsEqualTo("Apple Tart");
        await Assert.That(saved.GetProperty("duplicates").GetArrayLength()).IsEqualTo(0);
    }

    [Test]
    public async Task A_draft_gives_the_yield_read_by_code_and_times_rounded_up_to_minutes()
    {
        var draft = ImportDraft.From(
            new ExtractedRecipe
            {
                Title = "Chili",
                Ingredients = ["1 onion"],
                StepSections = [new(null, ["Cook."])],
                Yield = "Serves 6",
                PrepTime = TimeSpan.FromSeconds(601),
                CookTime = TimeSpan.FromMinutes(30),
                Method = ExtractionSource.JsonLd,
            }
        )!;

        var read = (await GetImportJsonAsync(CreateDraftedImport(draft))).GetProperty("draft");

        await Assert.That(read.GetProperty("yield").GetString()).IsEqualTo("Serves 6");
        await Assert
            .That(read.GetProperty("parsedYield").GetRawText())
            .IsEqualTo(
                """{"amount":{"numerator":6,"denominator":1},"amountTo":null,"unit":"servings"}"""
            );
        await Assert.That(read.GetProperty("prepMinutes").GetInt32()).IsEqualTo(11);
        await Assert.That(read.GetProperty("cookMinutes").GetInt32()).IsEqualTo(30);
        await Assert.That(read.GetProperty("totalMinutes").ValueKind).IsEqualTo(JsonValueKind.Null);
        await Assert.That(read.GetProperty("prepTimeSeconds").GetInt64()).IsEqualTo(601);
    }

    [Test]
    public async Task A_draft_without_a_yield_or_times_has_none()
    {
        var draft = ImportDraft.From(
            new ExtractedRecipe
            {
                Title = "Chili",
                Ingredients = ["1 onion"],
                Method = ExtractionSource.JsonLd,
            }
        )!;

        var read = (await GetImportJsonAsync(CreateDraftedImport(draft))).GetProperty("draft");

        await Assert.That(read.GetProperty("parsedYield").ValueKind).IsEqualTo(JsonValueKind.Null);
        await Assert.That(read.GetProperty("prepMinutes").ValueKind).IsEqualTo(JsonValueKind.Null);
    }

    [Test]
    public async Task A_draft_gives_the_tags_the_page_offers()
    {
        var draft = ImportDraft.From(
            new ExtractedRecipe
            {
                Title = "Chili",
                Ingredients = ["1 onion"],
                Keywords = ["weeknight, one pot"],
                Categories = ["Dinner"],
                Method = ExtractionSource.JsonLd,
            }
        )!;

        var read = (await GetImportJsonAsync(CreateDraftedImport(draft))).GetProperty("draft");

        await Assert
            .That(read.GetProperty("suggestedTags").GetRawText())
            .IsEqualTo("""["weeknight","one pot","Dinner"]""");
    }

    [Test]
    public async Task A_draft_with_parts_a_model_filled_in_marks_them_and_its_lines_and_needs_review()
    {
        var draft = CreatePageTextDraft();

        var read = (await GetImportJsonAsync(CreateDraftedImport(draft))).GetProperty("draft");

        await Assert.That(read.GetProperty("needsAiReview").GetBoolean()).IsTrue();
        await Assert
            .That(read.GetProperty("aiFilled").GetRawText())
            .IsEqualTo("""{"title":true,"ingredients":true,"steps":false}""");
        await Assert.That(read.GetProperty("method").GetString()).IsEqualTo("PageText");
        await Assert
            .That(
                read.GetProperty("ingredientGroups")[0]
                    .GetProperty("lines")
                    .EnumerateArray()
                    .Select(l => l.GetProperty("suggestedByAi").GetBoolean())
            )
            .IsEquivalentTo([false, true], CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_draft_with_nothing_from_a_model_says_so()
    {
        var draft = ImportDraft.From(
            new ExtractedRecipe { Title = "Pie", Method = ExtractionSource.JsonLd }
        )!;

        var read = (await GetImportJsonAsync(CreateDraftedImport(draft))).GetProperty("draft");

        await Assert.That(read.GetProperty("needsAiReview").GetBoolean()).IsFalse();
        await Assert
            .That(read.GetProperty("aiFilled").GetRawText())
            .IsEqualTo("""{"title":false,"ingredients":false,"steps":false}""");
    }

    [Test]
    public async Task A_drafted_pasted_text_import_has_its_kind_and_text_and_no_address_and_the_text_goes_once_it_is_saved()
    {
        const string text = "Pie\nIngredients\n2 apples\nMethod\nBake.";
        var pasted = new Import(
            ImportId,
            null,
            ImportStatus.Drafted,
            Sam,
            Day,
            null,
            CreatePageSnapshot(contentType: "text/plain", charset: "utf-8"),
            ImportDraft.From(PastedTextReader.Read(text))!,
            Kind: ImportSourceKind.Text,
            Text: text
        );

        var drafted = await GetImportJsonAsync(pasted);
        var saved = await GetImportJsonAsync(
            pasted with
            {
                Status = ImportStatus.Saved,
                RecipeId = Guid.NewGuid(),
            }
        );

        await Assert.That(drafted.GetProperty("kind").GetString()).IsEqualTo("Text");
        await Assert.That(drafted.GetProperty("url").ValueKind).IsEqualTo(JsonValueKind.Null);
        await Assert
            .That(drafted.GetProperty("snapshot").GetProperty("finalUrl").ValueKind)
            .IsEqualTo(JsonValueKind.Null);
        await Assert.That(drafted.GetProperty("text").GetString()).IsEqualTo(text);
        await Assert
            .That(drafted.GetProperty("draft").GetProperty("method").GetString())
            .IsEqualTo("PastedText");
        await Assert
            .That(drafted.GetProperty("draft").GetProperty("unsplit").GetBoolean())
            .IsFalse();
        await Assert.That(saved.GetProperty("text").ValueKind).IsEqualTo(JsonValueKind.Null);
    }

    [Test]
    public async Task A_drafted_file_import_has_its_kind_name_and_text_and_no_address_and_the_text_goes_once_it_is_saved()
    {
        const string text = "Pie\nIngredients\n2 apples\nMethod\nBake.";
        var file = new Import(
            ImportId,
            null,
            ImportStatus.Drafted,
            Sam,
            Day,
            null,
            CreatePageSnapshot(contentType: "application/pdf"),
            ImportDraft.From(
                PastedTextReader.Read(text) with
                {
                    Method = ExtractionSource.DocumentText,
                }
            )!,
            Kind: ImportSourceKind.File,
            Text: text,
            FileName: "pie.pdf"
        );

        var drafted = await GetImportJsonAsync(file);
        var saved = await GetImportJsonAsync(
            file with
            {
                Status = ImportStatus.Saved,
                RecipeId = Guid.NewGuid(),
            }
        );

        await Assert.That(drafted.GetProperty("kind").GetString()).IsEqualTo("File");
        await Assert.That(drafted.GetProperty("fileName").GetString()).IsEqualTo("pie.pdf");
        await Assert.That(drafted.GetProperty("url").ValueKind).IsEqualTo(JsonValueKind.Null);
        await Assert.That(drafted.GetProperty("text").GetString()).IsEqualTo(text);
        await Assert
            .That(drafted.GetProperty("draft").GetProperty("method").GetString())
            .IsEqualTo("DocumentText");
        await Assert.That(saved.GetProperty("text").ValueKind).IsEqualTo(JsonValueKind.Null);
    }

    [Test]
    public async Task A_draft_read_from_a_picture_is_an_image_read_that_needs_review_and_has_no_text()
    {
        var draft = ImportDraft.From(
            new ExtractedRecipe
            {
                Title = "Soup",
                Ingredients = ["1 onion"],
                StepSections = [new(null, ["Chop."])],
                Method = ExtractionSource.ImageRead,
            }
        )! with
        {
            AiFilled = new AiFilledParts(true, true, true),
            AiModels = ["a-model"],
        };
        var read = new Import(
            ImportId,
            null,
            ImportStatus.Drafted,
            Sam,
            Day,
            null,
            null,
            draft,
            Kind: ImportSourceKind.File,
            FileName: "card.jpg",
            SourcePictures: 2
        );

        var detail = await GetImportJsonAsync(read);
        await Assert.That(detail.GetProperty("sourcePictures").GetInt32()).IsEqualTo(2);

        await Assert
            .That(detail.GetProperty("draft").GetProperty("method").GetString())
            .IsEqualTo("ImageRead");
        await Assert
            .That(detail.GetProperty("draft").GetProperty("needsAiReview").GetBoolean())
            .IsTrue();
        await Assert.That(detail.GetProperty("text").ValueKind).IsEqualTo(JsonValueKind.Null);
    }

    [Test]
    [MethodDataSource(nameof(ListMethods))]
    public async Task Every_method_a_draft_was_read_by_has_its_name_on_the_wire(
        ExtractionSource method
    )
    {
        var draft = ImportDraft.From(Pie with { Method = method })!;

        var read = await GetImportJsonAsync(CreateDraftedImport(draft));

        await Assert
            .That(read.GetProperty("draft").GetProperty("method").GetString())
            .IsEqualTo(method.ToString());
    }

    [Test]
    [MethodDataSource(nameof(ListStatuses))]
    public async Task Every_state_has_its_name_on_the_wire_and_carries_only_what_that_state_holds(
        ImportStatus status
    )
    {
        var recipe = Guid.NewGuid();
        var import = new Import(
            ImportId,
            Page,
            status,
            Sam,
            Day,
            status == ImportStatus.Failed ? ImportFailure.TooLarge : null,
            status is ImportStatus.Fetched or ImportStatus.Drafted or ImportStatus.Saved
                ? CreatePageSnapshot(Page)
                : null,
            status is ImportStatus.Drafted or ImportStatus.Saved ? ImportDraft.From(Pie) : null,
            status == ImportStatus.Saved ? recipe : null,
            status == ImportStatus.RecipeDeleted ? Day : null
        );

        var read = await GetImportJsonAsync(import);

        await Assert.That(read.GetProperty("state").GetString()).IsEqualTo(status.ToString());
        await Assert
            .That(read.GetProperty("draft").ValueKind)
            .IsEqualTo(status == ImportStatus.Drafted ? JsonValueKind.Object : JsonValueKind.Null);
        await Assert
            .That(read.GetProperty("recipeId").ValueKind)
            .IsEqualTo(status == ImportStatus.Saved ? JsonValueKind.String : JsonValueKind.Null);
        await Assert
            .That(read.GetProperty("recipeDeletedAt").ValueKind)
            .IsEqualTo(
                status == ImportStatus.RecipeDeleted ? JsonValueKind.String : JsonValueKind.Null
            );
        await Assert
            .That(read.GetProperty("snapshot").ValueKind)
            .IsEqualTo(
                status is ImportStatus.Fetched or ImportStatus.Drafted or ImportStatus.Saved
                    ? JsonValueKind.Object
                    : JsonValueKind.Null
            );
        await Assert
            .That(
                read.GetProperty("failure").ValueKind == JsonValueKind.Object
                    ? read.GetProperty("failure").GetProperty("code").GetString()
                    : null
            )
            .IsEqualTo(status == ImportStatus.Failed ? "TooLarge" : null);
    }

    [Test]
    public async Task An_import_waiting_for_a_choice_lists_the_recipes_found_and_those_chosen_so_far()
    {
        var chosen = CreateQueuedImport() with
        {
            Id = Guid.NewGuid(),
            SourceUrl = null,
            Kind = ImportSourceKind.Text,
            ParentId = ImportId,
            PartIndex = 1,
            PartTitle = "Stew",
        };
        var waiting = new Import(
            ImportId,
            null,
            ImportStatus.NeedsChoice,
            Sam,
            Day,
            null,
            CreatePageSnapshot(contentType: "application/pdf"),
            Kind: ImportSourceKind.File,
            FileName: "book.pdf",
            Found:
            [
                new FoundRecipe(0, "Soup", 3, 2, ["1 onion", "Chop."], "text"),
                new FoundRecipe(1, "Stew", 4, 5, [], "text"),
            ],
            Children: [chosen]
        );

        var read = await GetImportJsonAsync(waiting);

        await Assert.That(read.GetProperty("state").GetString()).IsEqualTo("NeedsChoice");
        await Assert
            .That(read.GetProperty("found").EnumerateArray().Select(f => f.GetRawText()))
            .IsEquivalentTo(
                [
                    """{"index":0,"title":"Soup","ingredientLines":3,"steps":2,"preview":["1 onion","Chop."]}""",
                    """{"index":1,"title":"Stew","ingredientLines":4,"steps":5,"preview":[]}""",
                ],
                CollectionOrdering.Matching
            );
        await Assert
            .That(read.GetProperty("children").EnumerateArray().Single().GetRawText())
            .IsEqualTo(
                $$"""{"id":"{{chosen.Id}}","kind":"Text","state":"Queued","name":"Stew","startedAt":"2026-12-09T12:00:00+00:00","failure":null,"parentId":"{{ImportId}}","partIndex":1,"recipeId":null,"fileName":null,"linesToCheck":null,"recipesFound":null,"recipesLeft":null}"""
            );
    }

    [Test]
    public async Task An_import_chosen_from_a_document_names_its_parent_and_place_and_any_other_leaves_those_members_out()
    {
        var child = CreateQueuedImport() with { ParentId = Guid.NewGuid(), PartIndex = 3 };

        var chosen = await GetImportJsonAsync(child);
        var plain = await GetImportJsonAsync(CreateQueuedImport());

        await Assert
            .That(chosen.GetProperty("parentId").GetGuid())
            .IsEqualTo(child.ParentId!.Value);
        await Assert.That(chosen.GetProperty("partIndex").GetInt32()).IsEqualTo(3);
        foreach (var member in new[] { "parentId", "partIndex", "found", "children", "image" })
            await Assert.That(plain.TryGetProperty(member, out _)).IsFalse();
    }

    [Test]
    public async Task A_kept_photo_is_an_image_object_with_its_size_and_version_and_never_a_blob_or_an_address()
    {
        var original = new BlobId(Guid.NewGuid());
        var preview = new BlobId(Guid.NewGuid());
        var import = CreateDraftedImport(ImportDraft.From(Pie)!) with
        {
            Image = ImportImage.Kept(original, preview, ImageFormat.Jpeg, 1536, 1536),
        };

        var read = await GetImportJsonAsync(import);

        await Assert
            .That(read.GetProperty("image").GetRawText())
            .IsEqualTo(
                $$"""{"state":"Kept","width":1536,"height":1536,"version":"{{preview.Value:N}}","failureReason":null}"""
            );
    }

    [Test]
    public async Task A_photo_still_being_fetched_is_an_image_object_with_no_size_or_version()
    {
        var import = CreateDraftedImport(ImportDraft.From(Pie)!) with
        {
            Image = ImportImage.Fetching,
        };

        var read = await GetImportJsonAsync(import);

        await Assert
            .That(read.GetProperty("image").GetRawText())
            .IsEqualTo(
                """{"state":"Fetching","width":0,"height":0,"version":"","failureReason":null}"""
            );
    }

    [Test]
    [Arguments(
        ImportImageFailure.TooSmall,
        "The page's picture is too small to be a photo, so it was not copied."
    )]
    [Arguments(ImportImageFailure.TooLarge, "The page's photo is too large to copy.")]
    [Arguments(
        ImportImageFailure.NotAnImage,
        "The page's photo is not a picture that can be used."
    )]
    [Arguments(
        ImportImageFailure.Unsupported,
        "The page's photo is not a picture that can be used."
    )]
    [Arguments(ImportImageFailure.TimedOut, "The page's photo took too long to fetch.")]
    [Arguments(ImportImageFailure.BlockedAddress, "The page's photo may not be fetched.")]
    [Arguments(ImportImageFailure.NotAllowedByRobots, "The page's photo may not be fetched.")]
    [Arguments(ImportImageFailure.NotAnAddress, "The page's photo could not be copied.")]
    [Arguments(ImportImageFailure.Unreachable, "The page's photo could not be copied.")]
    [Arguments(ImportImageFailure.BadStatus, "The page's photo could not be copied.")]
    [Arguments(ImportImageFailure.Unavailable, "The page's photo could not be copied.")]
    public async Task A_photo_that_could_not_be_copied_says_why_in_a_sentence(
        ImportImageFailure failure,
        string sentence
    )
    {
        var import = CreateDraftedImport(ImportDraft.From(Pie)!) with
        {
            Image = ImportImage.Failed(failure),
        };

        var read = await GetImportJsonAsync(import);

        var image = read.GetProperty("image");
        await Assert.That(image.GetProperty("state").GetString()).IsEqualTo("Failed");
        await Assert.That(image.GetProperty("failureReason").GetString()).IsEqualTo(sentence);
    }

    [Test]
    [Arguments(ImportFailure.NoTextLayer, "scan or a photo", "AI model")]
    [Arguments(ImportFailure.Unreadable, "could not be read")]
    [Arguments(ImportFailure.PasswordProtected, "password")]
    [Arguments(ImportFailure.TooLong, "more pages or more text")]
    [Arguments(ImportFailure.NeedsModel, "A photo or a scan")]
    [Arguments(ImportFailure.TooManyPages, "more than 10 pages")]
    [Arguments(ImportFailure.TooManyImages, "more than 10")]
    [Arguments(ImportFailure.ModelKeyNotUsable, "own AI key could not be used")]
    public async Task A_failed_file_import_says_why_in_plain_words(
        ImportFailure failure,
        string phrase,
        string? alsoPhrase = null
    )
    {
        var import = new Import(
            ImportId,
            null,
            ImportStatus.Failed,
            Sam,
            Day,
            failure,
            null,
            Kind: ImportSourceKind.File,
            FileName: "stew.pdf"
        );

        var read = await GetImportJsonAsync(import);

        var failed = read.GetProperty("failure");
        await Assert.That(failed.GetProperty("code").GetString()).IsEqualTo(failure.ToString());
        await Assert.That(failed.GetProperty("message").GetString()).Contains(phrase);
        if (alsoPhrase is not null)
            await Assert.That(failed.GetProperty("message").GetString()).Contains(alsoPhrase);
    }

    [Test]
    [MethodDataSource(nameof(ListFailures))]
    public async Task Every_failure_has_its_name_on_the_wire_and_a_sentence(ImportFailure failure)
    {
        var failed = CreateQueuedImport() with { Status = ImportStatus.Failed, Failure = failure };

        var read = await GetImportJsonAsync(failed);

        await Assert
            .That(read.GetProperty("failure").GetProperty("code").GetString())
            .IsEqualTo(failure.ToString());
        await Assert
            .That(read.GetProperty("failure").GetProperty("message").GetString())
            .IsNotEmpty();
    }

    [Test]
    public async Task Every_failure_has_a_sentence_of_its_own()
    {
        var sentences = new List<string?>();
        foreach (var failure in Enum.GetValues<ImportFailure>())
        {
            var read = await GetImportJsonAsync(
                CreateQueuedImport() with
                {
                    Status = ImportStatus.Failed,
                    Failure = failure,
                }
            );
            sentences.Add(read.GetProperty("failure").GetProperty("message").GetString());
        }

        await Assert.That(sentences.Distinct().Count()).IsEqualTo(sentences.Count);
        await Assert.That(sentences.All(s => !string.IsNullOrEmpty(s))).IsTrue();
    }

    public static IEnumerable<ExtractionSource> ListMethods() => Enum.GetValues<ExtractionSource>();

    public static IEnumerable<ImportStatus> ListStatuses() => Enum.GetValues<ImportStatus>();

    public static IEnumerable<ImportFailure> ListFailures() => Enum.GetValues<ImportFailure>();

    private static ImportDraft CreatePageTextDraft() =>
        ImportDraft.From(
            new ExtractedRecipe
            {
                Title = "Pie",
                Ingredients = ["1 apple", "– 2 cups flour"],
                Method = ExtractionSource.PageText,
            }
        )! with
        {
            AiFilled = new AiFilledParts(true, true, false),
            AiModels = ["a-model"],
            IngredientGroups =
            [
                new ImportDraftIngredientGroup(
                    null,
                    [
                        ImportDraftLine.From("1 apple"),
                        new ImportDraftLine("– 2 cups flour", null, "flour", null, false)
                        {
                            SuggestedByAi = true,
                        },
                    ]
                ),
            ],
        };
}
