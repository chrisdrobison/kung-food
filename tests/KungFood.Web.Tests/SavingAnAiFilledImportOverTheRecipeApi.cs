using System.Text.Json;
using KungFood.Contracts;
using KungFood.Domain.Blobs;
using KungFood.Domain.Households;
using KungFood.Domain.Imports;
using KungFood.Repositories;
using KungFood.Testing;
using KungFood.Web.Auth;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Wolverine;
using LiveImportsController = KungFood.Web.Controllers.ImportsController;
using LiveRecipesController = KungFood.Web.Controllers.RecipesController;

namespace KungFood.Web.Tests;

// The real controllers and handlers, with an import whose draft holds what a model filled in.
public class SavingAnAiFilledImportOverTheRecipeApi
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly Guid Household = Guid.NewGuid();

    [Test]
    public async Task The_import_reads_back_with_the_marks_on_its_parts_and_lines_and_says_it_needs_review()
    {
        var (site, importId) = Drafted(PageTextDraft());
        using var _ = site;

        var read = await Imports(site).Get(Household, importId, CancellationToken.None);

        var draft = ValueOf<ImportDetail>(read).Draft!;
        await Assert.That(draft.NeedsAiReview).IsTrue();
        await Assert
            .That(draft.AiFilled)
            .IsEqualTo(new ImportDraftAiPartsDetail(true, true, false));
        await Assert.That(draft.Method).IsEqualTo(ImportDraftMethod.PageText);
        await Assert
            .That(draft.IngredientGroups.Single().Lines.Select(l => l.SuggestedByAi))
            .IsEquivalentTo([false, true]);
        await Assert
            .That(JsonSerializer.Serialize(draft, Json))
            .Contains("\"aiFilled\":{\"title\":true,\"ingredients\":true,\"steps\":false}")
            .And.Contains("\"suggestedByAi\":true");
    }

    [Test]
    public async Task A_draft_with_nothing_from_a_model_says_so_on_the_wire()
    {
        var (site, importId) = Drafted(
            ImportDraft.From(
                new ExtractedRecipe { Title = "Pie", Method = ExtractedMethod.JsonLd }
            )!
        );
        using var _ = site;

        var read = await Imports(site).Get(Household, importId, CancellationToken.None);

        var draft = ValueOf<ImportDetail>(read).Draft!;
        await Assert.That(draft.NeedsAiReview).IsFalse();
        await Assert
            .That(draft.AiFilled)
            .IsEqualTo(new ImportDraftAiPartsDetail(false, false, false));
    }

    [Test]
    public async Task Saving_without_the_confirmation_is_a_409_with_its_problem_type_and_nothing_is_saved()
    {
        var (site, importId) = Drafted(PageTextDraft());
        using var _ = site;

        var refused = await Recipes(site)
            .Create(
                Household,
                Body<NewRecipe>($$"""{"title":"Pie","importId":"{{importId}}"}"""),
                CancellationToken.None
            );
        var falseFlag = await Recipes(site)
            .Create(
                Household,
                Body<NewRecipe>(
                    $$"""{"title":"Pie","importId":"{{importId}}","aiReviewed":false}"""
                ),
                CancellationToken.None
            );

        await Assert.That(StatusOf(refused)).IsEqualTo(StatusCodes.Status409Conflict);
        await Assert
            .That(ProblemOf(refused).Type)
            .IsEqualTo("urn:kungfood:problem:import-needs-ai-review");
        await Assert.That(StatusOf(falseFlag)).IsEqualTo(StatusCodes.Status409Conflict);
        var read = await Imports(site).Get(Household, importId, CancellationToken.None);
        await Assert.That(ValueOf<ImportDetail>(read).State).IsEqualTo(ImportState.Drafted);
    }

    [Test]
    public async Task Saving_with_the_confirmation_makes_the_recipe_and_its_provenance_names_the_model()
    {
        var (site, importId) = Drafted(PageTextDraft());
        using var _ = site;

        var created = await Recipes(site)
            .Create(
                Household,
                Body<NewRecipe>(
                    $$"""{"title":"Pie","importId":"{{importId}}","aiReviewed":true}"""
                ),
                CancellationToken.None
            );

        var detail = ValueOf<RecipeDetail>(created);
        await Assert.That(StatusOf(created)).IsEqualTo(StatusCodes.Status201Created);
        await Assert.That(detail.Provenance!.AiModel).IsEqualTo("a-model");
        await Assert.That(detail.Provenance.Method).IsEqualTo(ImportDraftMethod.PageText);
    }

    private static ImportDraft PageTextDraft() =>
        ImportDraft.From(
            new ExtractedRecipe
            {
                Title = "Pie",
                Ingredients = ["1 apple", "– 2 cups flour"],
                Method = ExtractedMethod.PageText,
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

    private static (WebApplicationFactory<Program> Site, Guid ImportId) Drafted(ImportDraft draft)
    {
        var imports = new InMemoryImportRepository();
        var site = new BuiltSite().WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IRecipeRepository>();
                services.AddSingleton<IRecipeRepository, InMemoryRecipeRepository>();
                services.RemoveAll<IImportRepository>();
                services.AddSingleton<IImportRepository>(imports);
            })
        );
        var id = Guid.NewGuid();
        imports
            .AddAsync(
                Household,
                new Import(
                    id,
                    new Uri("https://recipes.example/pie"),
                    ImportStatus.Drafted,
                    Guid.NewGuid(),
                    DateTimeOffset.UnixEpoch,
                    null,
                    new PageSnapshot(
                        new BlobId(Guid.NewGuid()),
                        new Uri("https://recipes.example/pie"),
                        DateTimeOffset.UnixEpoch,
                        "ab",
                        "text/html",
                        3
                    ),
                    draft
                )
            )
            .GetAwaiter()
            .GetResult();
        return (site, id);
    }

    private static HttpContext HttpOf(WebApplicationFactory<Program> site)
    {
        var scope = site.Services.CreateScope();
        var http = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        http.Features.Set(new CallerFeature(new Caller(Guid.NewGuid(), Household)));
        return http;
    }

    private static LiveRecipesController Recipes(WebApplicationFactory<Program> site)
    {
        var http = HttpOf(site);
        return new LiveRecipesController(http.RequestServices.GetRequiredService<IMessageBus>())
        {
            ControllerContext = new ControllerContext { HttpContext = http },
        };
    }

    private static LiveImportsController Imports(WebApplicationFactory<Program> site)
    {
        var http = HttpOf(site);
        return new LiveImportsController(http.RequestServices.GetRequiredService<IMessageBus>())
        {
            ControllerContext = new ControllerContext { HttpContext = http },
        };
    }

    private static T Body<T>(string json) => JsonSerializer.Deserialize<T>(json, Json)!;

    private static T ValueOf<T>(ActionResult<T> result) => (T)((ObjectResult)result.Result!).Value!;

    private static ProblemDetails ProblemOf<T>(ActionResult<T> result) =>
        (ProblemDetails)((ObjectResult)result.Result!).Value!;

    private static int StatusOf<T>(ActionResult<T> result) =>
        ((ObjectResult)result.Result!).StatusCode ?? StatusCodes.Status200OK;
}
