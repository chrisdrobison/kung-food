using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentResults;
using KungFood.Application.Imports;
using KungFood.Application.Recipes;
using KungFood.Domain.Imports;
using KungFood.Domain.Recipes;
using static KungFood.Web.Tests.ImportsEdge;

namespace KungFood.Web.Tests;

// `POST .../recipes` with an `importId`, at its edge only: how the import fields bind, the provenance on the wire and the import problems.
// What saving does is tested on Postgres, in KungFood.Integration.Tests/Imports; the rest of the endpoint is in RecipesOverTheApi.
public class SavingAnImportOverTheApi
{
    private static readonly Guid RecipeId = Guid.NewGuid();
    private static readonly string Recipes = $"/api/households/{Household}/recipes";

    private static Recipe Bare(RecipeProvenance? provenance = null) =>
        new(RecipeId, "Pie", [], [], Day, Day, 1, provenance);

    [Test]
    [Arguments(null, null, false, true)]
    [Arguments(true, null, true, true)]
    [Arguments(false, null, false, true)]
    [Arguments(null, false, false, false)]
    [Arguments(true, true, true, true)]
    public async Task The_import_the_confirmation_and_the_photo_choice_reach_the_command_as_sent_and_the_photo_is_kept_unless_declined(
        bool? aiReviewed,
        bool? keepPhoto,
        bool expectedAiReviewed,
        bool expectedKeepPhoto
    )
    {
        using var site = Site();
        var got = new List<CreateRecipe>();
        site.Bus.WhenInvokedMessageOf<CreateRecipe>(c =>
            {
                got.Add(c);
                return true;
            })
            .RespondWith(Result.Ok(Bare()));

        var response = await site.Client(Sam)
            .PostAsJsonAsync(
                Recipes,
                new
                {
                    title = "Pie",
                    importId = ImportId,
                    aiReviewed,
                    keepPhoto,
                }
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(got.Single().ImportId).IsEqualTo(ImportId);
        await Assert.That(got.Single().AiReviewed).IsEqualTo(expectedAiReviewed);
        await Assert.That(got.Single().KeepPhoto).IsEqualTo(expectedKeepPhoto);
    }

    [Test]
    public async Task A_provenance_in_the_request_never_reaches_the_command_and_a_recipe_without_an_import_has_none_on_the_wire()
    {
        using var site = Site();
        var got = new List<CreateRecipe>();
        site.Bus.WhenInvokedMessageOf<CreateRecipe>(c =>
            {
                got.Add(c);
                return true;
            })
            .RespondWith(Result.Ok(Bare()));

        var response = await site.Client(Sam)
            .PostAsJsonAsync(
                Recipes,
                new
                {
                    title = "Pie",
                    provenance = new { sourceUrl = "https://evil.example/", parserVersion = 9 },
                }
            );

        await Assert.That(got.Single().Provenance).IsNull();
        await Assert.That(got.Single().ImportId).IsNull();
        await Assert
            .That(await response.Content.ReadAsStringAsync())
            .Contains("\"provenance\":null");
    }

    [Test]
    public async Task A_recipe_saved_from_a_web_page_carries_its_provenance_with_the_final_address_and_the_model_that_filled_gaps()
    {
        using var site = Site();
        site.Bus.WhenInvokedMessageOf<CreateRecipe>()
            .RespondWith(
                Result.Ok(
                    Bare(
                        new RecipeProvenance(
                            new Uri("https://recipes.example/pie-final"),
                            ExtractedMethod.PageText,
                            ImportId,
                            Day,
                            7,
                            AiModel: "a-model"
                        )
                    )
                )
            );

        var response = await site.Client(Sam)
            .PostAsJsonAsync(Recipes, new { title = "Pie", importId = ImportId });

        var provenance = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty(
            "provenance"
        );
        await Assert
            .That(provenance.GetRawText())
            .IsEqualTo(
                $$"""{"sourceUrl":"https://recipes.example/pie-final","method":"PageText","importId":"{{ImportId}}","importedAt":"2026-12-09T12:00:00+00:00","parserVersion":7,"aiModel":"a-model","kind":"Url","fileName":null,"assistantTokenName":null}"""
            );
    }

    [Test]
    [Arguments(ExtractedMethod.JsonLd, "Url")]
    [Arguments(ExtractedMethod.Microdata, "Url")]
    [Arguments(ExtractedMethod.PageText, "Url")]
    [Arguments(ExtractedMethod.PastedText, "Text")]
    [Arguments(ExtractedMethod.DocumentText, "File")]
    [Arguments(ExtractedMethod.ImageRead, "File")]
    [Arguments(ExtractedMethod.AssistantSaved, "Assistant")]
    public async Task Each_method_a_recipe_was_read_by_has_its_name_and_source_kind_on_the_wire(
        ExtractedMethod method,
        string kind
    )
    {
        using var site = Site();
        site.Bus.WhenInvokedMessageOf<CreateRecipe>()
            .RespondWith(
                Result.Ok(
                    Bare(new RecipeProvenance(null, method, ImportId, Day, 7, FileName: "pie.pdf"))
                )
            );

        var response = await site.Client(Sam)
            .PostAsJsonAsync(Recipes, new { title = "Pie", importId = ImportId });

        var provenance = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty(
            "provenance"
        );
        await Assert
            .That(provenance.GetProperty("method").GetString())
            .IsEqualTo(method.ToString());
        await Assert.That(provenance.GetProperty("kind").GetString()).IsEqualTo(kind);
        await Assert
            .That(provenance.GetProperty("sourceUrl").ValueKind)
            .IsEqualTo(JsonValueKind.Null);
        await Assert.That(provenance.GetProperty("fileName").GetString()).IsEqualTo("pie.pdf");
    }

    [Test]
    [Arguments("no-such-import", 404, "There is no import with that id in this household.")]
    [Arguments("import-has-no-draft", 409, "The import has no draft to save a recipe from.")]
    [Arguments("import-already-saved", 409, "A recipe was already saved from that import.")]
    [Arguments(
        "import-needs-ai-review",
        409,
        "Parts of that import's draft were filled in by a model. Check them and send aiReviewed: true to save."
    )]
    public async Task Each_import_refusal_is_its_problem_with_its_status_and_its_sentence(
        string slug,
        int status,
        string detail
    )
    {
        using var site = Site();
        IError refusal = slug switch
        {
            "no-such-import" => new NoSuchImport(),
            "import-has-no-draft" => new ImportHasNoDraft(),
            "import-already-saved" => new ImportAlreadySaved(),
            _ => new ImportNeedsAiReview(),
        };
        site.Bus.WhenInvokedMessageOf<CreateRecipe>().RespondWith(Result.Fail<Recipe>(refusal));

        var response = await site.Client(Sam)
            .PostAsJsonAsync(Recipes, new { title = "Pie", importId = ImportId });

        var problem = await AssertProblem(response, status, slug);
        await Assert.That(problem.GetProperty("detail").GetString()).IsEqualTo(detail);
    }
}
