using System.Text.Json;
using KungFood.Contracts;
using KungFood.Domain.Households;
using KungFood.Domain.Imports;
using KungFood.Repositories;
using KungFood.Testing;
using KungFood.Web.Auth;
using KungFood.Web.Mapping;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Wolverine;
using LiveRecipesController = KungFood.Web.Controllers.RecipesController;

namespace KungFood.Web.Tests;

// The real controller and handlers behind the API host, with the recipes held in memory.
public class RecipeFactsOverTheRecipeApi
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly Guid Household = Guid.NewGuid();

    private const string WithFacts = """
        {"title":"Chili",
         "yield":{"amount":{"numerator":6,"denominator":1},"unit":"servings"},
         "prepMinutes":10,"cookMinutes":30,
         "notes":["Better the next day."]}
        """;

    [Test]
    public async Task A_recipe_created_with_a_yield_times_and_notes_reads_them_on_the_wire()
    {
        using var site = Site();
        var recipes = Recipes(site);

        var created = await recipes.Create(
            Household,
            Body<NewRecipe>(WithFacts),
            CancellationToken.None
        );

        var detail = ValueOf<RecipeDetail>(created);
        await Assert.That(StatusOf(created)).IsEqualTo(StatusCodes.Status201Created);
        await Assert
            .That(detail.Yield)
            .IsEqualTo(new YieldDetail(new Fraction(6, 1), null, "servings"));
        await Assert.That(detail.PrepMinutes).IsEqualTo(10);
        await Assert.That(detail.CookMinutes).IsEqualTo(30);
        await Assert.That(detail.TotalMinutes).IsNull();
        await Assert.That(detail.Notes).IsEquivalentTo(["Better the next day."]);
        var written = JsonSerializer.Serialize(detail, Json);
        await Assert
            .That(written)
            .Contains("\"yield\":{\"amount\":{\"numerator\":6,\"denominator\":1}");
        await Assert.That(written).Contains("\"prepMinutes\":10");
        await Assert.That(written).DoesNotContain("totalMinutes");
    }

    [Test]
    public async Task A_recipe_without_them_leaves_all_five_off_the_wire()
    {
        using var site = Site();
        var recipes = Recipes(site);

        var created = await recipes.Create(
            Household,
            Body<NewRecipe>("""{"title":"Toast"}"""),
            CancellationToken.None
        );

        var written = JsonSerializer.Serialize(ValueOf<RecipeDetail>(created), Json);
        await Assert.That(written).DoesNotContain("\"yield\"");
        await Assert.That(written).DoesNotContain("Minutes");
        await Assert.That(written).DoesNotContain("\"notes\"");
    }

    [Test]
    public async Task A_yield_in_words_only_reads_back_without_an_amount()
    {
        using var site = Site();
        var recipes = Recipes(site);

        var created = await recipes.Create(
            Household,
            Body<NewRecipe>("""{"title":"Pie","yield":{"unit":"one 9-inch pie"}}"""),
            CancellationToken.None
        );

        await Assert
            .That(ValueOf<RecipeDetail>(created).Yield)
            .IsEqualTo(new YieldDetail(null, null, "one 9-inch pie"));
    }

    [Test]
    [Arguments("""{"title":"x","prepMinutes":0}""", "prepMinutes")]
    [Arguments("""{"title":"x","totalMinutes":10081}""", "totalMinutes")]
    [Arguments(
        """{"title":"x","yield":{"amount":{"numerator":0,"denominator":1}}}""",
        "yield.amount"
    )]
    [Arguments(
        """{"title":"x","yield":{"amountTo":{"numerator":6,"denominator":1}}}""",
        "yield.amountTo"
    )]
    [Arguments(
        """{"title":"x","notes":["a","b","c","d","e","f","g","h","i","j","k","l","m","n","o","p","q","r","s","t","u"]}""",
        "notes"
    )]
    public async Task A_bad_value_is_a_400_naming_the_field(string body, string field)
    {
        using var site = Site();
        var recipes = Recipes(site);

        var refused = await recipes.Create(
            Household,
            Body<NewRecipe>(body),
            CancellationToken.None
        );

        var problem = (ProblemDetails)((ObjectResult)refused.Result!).Value!;
        await Assert.That(StatusOf(refused)).IsEqualTo(StatusCodes.Status400BadRequest);
        await Assert.That(problem.Extensions["field"]).IsEqualTo(field);
        await Assert.That(problem.Type).IsEqualTo("urn:kungfood:problem:recipe-invalid");
    }

    [Test]
    public async Task An_update_replaces_the_facts_and_one_that_leaves_them_out_removes_them()
    {
        using var site = Site();
        var recipes = Recipes(site);
        var first = ValueOf<RecipeDetail>(
            await recipes.Create(Household, Body<NewRecipe>(WithFacts), CancellationToken.None)
        );

        var second = ValueOf<RecipeDetail>(
            await recipes.Update(
                Household,
                first.Id,
                Body<UpdatedRecipe>(
                    """
                    {"version":1,"title":"Chili",
                     "yield":{"amount":{"numerator":8,"denominator":1},"unit":"servings"},
                     "totalMinutes":45,"notes":["One.","Two."]}
                    """
                ),
                CancellationToken.None
            )
        );
        var third = ValueOf<RecipeDetail>(
            await recipes.Update(
                Household,
                first.Id,
                Body<UpdatedRecipe>("""{"version":2,"title":"Chili"}"""),
                CancellationToken.None
            )
        );

        await Assert.That(second.Yield!.Amount).IsEqualTo(new Fraction(8, 1));
        await Assert.That(second.PrepMinutes).IsNull();
        await Assert.That(second.TotalMinutes).IsEqualTo(45);
        await Assert.That(second.Notes).IsEquivalentTo(["One.", "Two."]);
        await Assert.That(third.Yield).IsNull();
        await Assert.That(third.Notes).IsNull();
    }

    [Test]
    public async Task The_changes_of_the_facts_are_told_with_their_own_kinds()
    {
        var six = new Domain.Recipes.RecipeYield(new Kitchen.Rational(6), null, "servings");
        var eight = new Domain.Recipes.RecipeYield(new Kitchen.Rational(8), null, "servings");

        var yield = new Domain.Recipes.YieldChanged(six, eight).ToDetail();
        var added = new Domain.Recipes.TimeChanged(
            Domain.Recipes.RecipeTime.Prep,
            null,
            10
        ).ToDetail();
        var removed = new Domain.Recipes.TimeChanged(
            Domain.Recipes.RecipeTime.Total,
            40,
            null
        ).ToDetail();
        var note = new Domain.Recipes.NoteChanged("Old.", "New.").ToDetail();
        var reordered = new Domain.Recipes.RecipePartsReordered(
            Domain.Recipes.RecipePart.Notes,
            null,
            null
        ).ToDetail();

        await Assert.That(yield.Kind).IsEqualTo(RecipeChangeKind.YieldChanged);
        await Assert.That(yield.PreviousYield!.Amount).IsEqualTo(new Fraction(6, 1));
        await Assert.That(yield.Yield!.Amount).IsEqualTo(new Fraction(8, 1));
        await Assert.That(added.Kind).IsEqualTo(RecipeChangeKind.PrepTimeChanged);
        await Assert.That(added.PreviousMinutes).IsNull();
        await Assert.That(added.Minutes).IsEqualTo(10);
        await Assert.That(removed.Kind).IsEqualTo(RecipeChangeKind.TotalTimeChanged);
        await Assert.That(removed.PreviousMinutes).IsEqualTo(40);
        await Assert.That(removed.Minutes).IsNull();
        await Assert.That(note.Kind).IsEqualTo(RecipeChangeKind.NoteChanged);
        await Assert.That(note.PreviousNote).IsEqualTo("Old.");
        await Assert.That(note.Note).IsEqualTo("New.");
        await Assert.That(reordered.Part).IsEqualTo(RecipePartKind.Notes);
    }

    [Test]
    public async Task An_import_draft_gives_the_yield_read_by_code_and_times_rounded_up_to_minutes()
    {
        var import = new Import(
            Guid.NewGuid(),
            new Uri("https://recipes.example/chili"),
            ImportStatus.Drafted,
            Guid.NewGuid(),
            DateTimeOffset.UnixEpoch,
            null,
            null,
            ImportDraft.From(
                new ExtractedRecipe
                {
                    Title = "Chili",
                    Ingredients = ["1 onion"],
                    StepSections = [new(null, ["Cook."])],
                    Yield = "Serves 6",
                    PrepTime = TimeSpan.FromSeconds(601),
                    CookTime = TimeSpan.FromMinutes(30),
                    Method = ExtractedMethod.JsonLd,
                }
            )
        );

        var draft = import.ToDetail().Draft!;

        await Assert.That(draft.Yield).IsEqualTo("Serves 6");
        await Assert
            .That(draft.ParsedYield)
            .IsEqualTo(new YieldDetail(new Fraction(6, 1), null, "servings"));
        await Assert.That(draft.PrepMinutes).IsEqualTo(11);
        await Assert.That(draft.CookMinutes).IsEqualTo(30);
        await Assert.That(draft.TotalMinutes).IsNull();
        await Assert.That(draft.PrepTimeSeconds).IsEqualTo(601);
    }

    [Test]
    public async Task An_import_draft_without_a_yield_has_none()
    {
        var import = new Import(
            Guid.NewGuid(),
            new Uri("https://recipes.example/chili"),
            ImportStatus.Drafted,
            Guid.NewGuid(),
            DateTimeOffset.UnixEpoch,
            null,
            null,
            ImportDraft.From(
                new ExtractedRecipe
                {
                    Title = "Chili",
                    Ingredients = ["1 onion"],
                    Method = ExtractedMethod.JsonLd,
                }
            )
        );

        var draft = import.ToDetail().Draft!;

        await Assert.That(draft.ParsedYield).IsNull();
        await Assert.That(draft.PrepMinutes).IsNull();
    }

    private static WebApplicationFactory<Program> Site() =>
        new BuiltSite().WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IRecipeRepository>();
                services.AddSingleton<IRecipeRepository, InMemoryRecipes>();
                services.RemoveAll<IRecipePhotoRepository>();
                services.AddSingleton<IRecipePhotoRepository, InMemoryRecipePhotoRepository>();
            })
        );

    private static LiveRecipesController Recipes(WebApplicationFactory<Program> site)
    {
        var scope = site.Services.CreateScope();
        var http = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        http.Features.Set(new CallerFeature(new Caller(Guid.NewGuid(), Household)));
        return new LiveRecipesController(scope.ServiceProvider.GetRequiredService<IMessageBus>())
        {
            ControllerContext = new ControllerContext { HttpContext = http },
        };
    }

    private static T Body<T>(string json) => JsonSerializer.Deserialize<T>(json, Json)!;

    private static T ValueOf<T>(ActionResult<T> result) =>
        ((ObjectResult)result.Result!).Value is ProblemDetails problem
            ? throw new InvalidOperationException($"{problem.Status}: {problem.Detail}")
            : (T)((ObjectResult)result.Result!).Value!;

    private static int StatusOf<T>(ActionResult<T> result) =>
        ((ObjectResult)result.Result!).StatusCode ?? StatusCodes.Status200OK;
}
