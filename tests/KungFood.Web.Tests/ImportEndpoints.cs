using System.Net;
using KungFood.Contracts;
using KungFood.Domain.Blobs;
using KungFood.Domain.Imports;
using KungFood.Web.Mapping;

namespace KungFood.Web.Tests;

public class ImportEndpoints
{
    [Test]
    [Arguments("POST", "")]
    [Arguments("GET", "/9d8f0a58-0b4e-4a37-9c5b-2a3f6a1c7e10")]
    public async Task The_import_endpoints_refuse_a_signed_out_request(string method, string path)
    {
        using var site = new BuiltSite();
        using var client = site.CreateClient();
        var request = new HttpRequestMessage(
            new HttpMethod(method),
            $"/api/households/{Guid.NewGuid()}/imports{path}"
        );
        request.Headers.Add("X-KF-Request", "1");

        var response = await client.SendAsync(request);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task Every_state_and_failure_has_a_contract_value_and_a_sentence_and_no_two_share_one()
    {
        var sentences = Enum.GetValues<ImportFailure>().Select(f => f.Sentence()).ToList();
        var snapshot = new PageSnapshot(
            new BlobId(Guid.NewGuid()),
            new Uri("https://recipes.example/pie"),
            DateTimeOffset.UnixEpoch,
            "ab",
            "text/html",
            3
        );

        var details = Enum.GetValues<ImportStatus>()
            .Select(status =>
                new Import(
                    Guid.NewGuid(),
                    new Uri("https://recipes.example/pie"),
                    status,
                    Guid.NewGuid(),
                    DateTimeOffset.UnixEpoch,
                    status == ImportStatus.Failed ? ImportFailure.TooLarge : null,
                    status is ImportStatus.Fetched or ImportStatus.Drafted or ImportStatus.Saved
                        ? snapshot
                        : null,
                    status is ImportStatus.Drafted or ImportStatus.Saved
                        ? ImportDraft.From(Pie)
                        : null,
                    status == ImportStatus.Saved ? SavedAs : null
                ).ToDetail()
            )
            .ToList();

        await Assert.That(sentences.Distinct().Count()).IsEqualTo(sentences.Count);
        await Assert.That(sentences.All(s => s.Length > 0)).IsTrue();
        await Assert
            .That(
                Enum.GetValues<ImportFailure>()
                    .Select(f => Enum.Parse<ImportFailureCode>(f.ToString()))
            )
            .IsNotEmpty();
        await Assert
            .That(details.Select(d => d.State))
            .IsEquivalentTo([
                ImportState.Queued,
                ImportState.Fetched,
                ImportState.Drafted,
                ImportState.NeedsChoice,
                ImportState.Failed,
                ImportState.Saved,
                ImportState.RecipeDeleted,
                ImportState.Discarded,
            ]);
        await Assert
            .That(details.Single(d => d.State == ImportState.Saved).RecipeId)
            .IsEqualTo(SavedAs);
        await Assert.That(details.Single(d => d.State == ImportState.Saved).Draft).IsNull();
        await Assert
            .That(details.Where(d => d.State != ImportState.Saved).All(d => d.RecipeId is null))
            .IsTrue();
        await Assert.That(details.Single(d => d.State == ImportState.Fetched).Snapshot).IsNotNull();
        await Assert.That(details.Single(d => d.State == ImportState.Fetched).Draft).IsNull();
        await Assert.That(details.Single(d => d.State == ImportState.Drafted).Draft).IsNotNull();
        await Assert
            .That(details.Single(d => d.State == ImportState.Failed).Failure!.Code)
            .IsEqualTo(ImportFailureCode.TooLarge);
    }

    [Test]
    public async Task A_draft_is_shaped_like_the_recipe_endpoints_lines_with_exact_fractions_a_range_and_the_unsure_flag()
    {
        var import = new Import(
            Guid.NewGuid(),
            new Uri("https://recipes.example/pie"),
            ImportStatus.Drafted,
            Guid.NewGuid(),
            DateTimeOffset.UnixEpoch,
            null,
            null,
            ImportDraft.From(Pie)
        );

        var draft = import.ToDetail().Draft!;

        await Assert.That(draft.Title).IsEqualTo("Apple Pie");
        var lines = draft.IngredientGroups.Single().Lines;
        await Assert.That(lines[0].Text).IsEqualTo("1 1/3 cups flour, sifted");
        await Assert.That(lines[0].Quantity).IsEqualTo(new Fraction(4, 3));
        await Assert.That(lines[0].QuantityTo).IsNull();
        await Assert.That(lines[0].Unit).IsEqualTo("cup");
        await Assert.That(lines[0].Food).IsEqualTo("flour");
        await Assert.That(lines[0].Note).IsEqualTo("sifted");
        await Assert.That(lines[0].Unsure).IsFalse();
        await Assert.That(lines[1].Quantity).IsEqualTo(new Fraction(2, 1));
        await Assert.That(lines[1].QuantityTo).IsEqualTo(new Fraction(3, 1));
        await Assert.That(lines[2].Text).IsEqualTo("???");
        await Assert.That(lines[2].Unsure).IsTrue();
        await Assert.That(lines[2].Quantity).IsNull();
        await Assert.That(draft.StepGroups.Single().Steps).IsEquivalentTo(["Bake."]);
        await Assert.That(draft.PrepTimeSeconds).IsEqualTo(900);
        await Assert.That(draft.CookTimeSeconds).IsNull();
        await Assert.That(draft.Method).IsEqualTo(ImportDraftMethod.JsonLd);
        await Assert.That(draft.Completeness.HasSteps).IsTrue();
        await Assert.That(draft.Completeness.HasImage).IsFalse();
    }

    [Test]
    public async Task A_line_that_was_read_but_looks_wrong_is_returned_as_doubtful_and_not_as_unsure()
    {
        var import = new Import(
            Guid.NewGuid(),
            new Uri("https://recipes.example/pie"),
            ImportStatus.Drafted,
            Guid.NewGuid(),
            DateTimeOffset.UnixEpoch,
            null,
            null,
            ImportDraft.From(Pie with { Ingredients = ["2 cups flour", "juice of ½ lemon", "???"] })
        );

        var lines = import.ToDetail().Draft!.IngredientGroups.Single().Lines;

        await Assert.That(lines.Select(line => line.Doubtful)).IsEquivalentTo([false, true, false]);
        await Assert.That(lines[1].Unsure).IsFalse();
        await Assert.That(lines[1].Food).IsEqualTo("juice of ½ lemon");
    }

    [Test]
    public async Task The_duplicates_of_a_drafted_import_are_listed_by_recipe_title_and_reason_and_are_empty_in_every_other_state()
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
        Import Make(ImportStatus status) =>
            new(
                Guid.NewGuid(),
                new Uri("https://recipes.example/pie"),
                status,
                Guid.NewGuid(),
                DateTimeOffset.UnixEpoch,
                null,
                null,
                draft
            );

        var drafted = Make(ImportStatus.Drafted).ToDetail();
        var saved = Make(ImportStatus.Saved).ToDetail();

        await Assert.That(drafted.Duplicates.Count).IsEqualTo(2);
        await Assert.That(drafted.Duplicates[0].RecipeId).IsEqualTo(existing);
        await Assert.That(drafted.Duplicates[0].Title).IsEqualTo("Apple Pie");
        await Assert.That(drafted.Duplicates[0].Reason).IsEqualTo(ImportDuplicateReason.SameSource);
        await Assert
            .That(drafted.Duplicates[1].Reason)
            .IsEqualTo(ImportDuplicateReason.SimilarContent);
        await Assert.That(saved.Duplicates).IsEmpty();
        await Assert
            .That(
                System.Text.Json.JsonSerializer.Serialize(
                    drafted.Duplicates[0],
                    new System.Text.Json.JsonSerializerOptions(
                        System.Text.Json.JsonSerializerDefaults.Web
                    )
                )
            )
            .IsEqualTo(
                $$"""{"recipeId":"{{existing}}","title":"Apple Pie","reason":"SameSource"}"""
            );
    }

    private static readonly Guid SavedAs = Guid.NewGuid();

    private static readonly ExtractedRecipe Pie = new()
    {
        Title = "Apple Pie",
        Ingredients = ["1 1/3 cups flour, sifted", "2-3 apples", "???"],
        StepSections = [new(null, ["Bake."])],
        PrepTime = TimeSpan.FromMinutes(15),
        Method = ExtractedMethod.JsonLd,
    };
}
