using System.Net;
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
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Wolverine;
using LiveRecipesController = KungFood.Web.Controllers.RecipesController;

namespace KungFood.Web.Tests;

// The real controller and handlers behind the API host, with the recipes held in memory.
public class RecipeTagsOverTheRecipeApi
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly Guid Household = Guid.NewGuid();

    [Test]
    public async Task A_recipe_created_with_tags_reads_them_back_as_typed_and_without_them_leaves_the_member_off_the_wire()
    {
        using var site = Site();
        var recipes = Recipes(site);

        var tagged = ValueOf<RecipeDetail>(
            await recipes.Create(
                Household,
                Body<NewRecipe>(
                    """{"title":"Chili","tags":["  Weeknight ","freezes   well",""]}"""
                ),
                CancellationToken.None
            )
        );
        var plain = ValueOf<RecipeDetail>(
            await recipes.Create(
                Household,
                Body<NewRecipe>("""{"title":"Toast"}"""),
                CancellationToken.None
            )
        );

        await Assert.That(string.Join("|", tagged.Tags!)).IsEqualTo("Weeknight|freezes well");
        await Assert
            .That(JsonSerializer.Serialize(tagged, Json))
            .Contains("\"tags\":[\"Weeknight\",\"freezes well\"]");
        await Assert.That(JsonSerializer.Serialize(plain, Json)).DoesNotContain("\"tags\"");
    }

    [Test]
    public async Task An_update_replaces_the_tags_and_one_that_leaves_them_out_removes_them()
    {
        using var site = Site();
        var recipes = Recipes(site);
        var first = ValueOf<RecipeDetail>(
            await recipes.Create(
                Household,
                Body<NewRecipe>("""{"title":"Chili","tags":["a","b"]}"""),
                CancellationToken.None
            )
        );

        var second = ValueOf<RecipeDetail>(
            await recipes.Update(
                Household,
                first.Id,
                Body<UpdatedRecipe>("""{"version":1,"title":"Chili","tags":["b","c"]}"""),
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

        await Assert.That(string.Join("|", second.Tags!)).IsEqualTo("b|c");
        await Assert.That(third.Tags).IsNull();
    }

    [Test]
    [Arguments("""["quick, easy"]""", "tags[0]", "has-comma")]
    [Arguments("""["ok","Vegan","vegan"]""", "tags[2]", "duplicate")]
    [Arguments("""["Crème","creme"]""", "tags[1]", "duplicate")]
    [Arguments("""["bell\u0007"]""", "tags[0]", "has-control-character")]
    public async Task A_bad_tag_is_the_recipe_tag_invalid_problem_naming_the_field_and_the_reason(
        string tags,
        string field,
        string reason
    )
    {
        using var site = Site();

        var refused = await Recipes(site)
            .Create(
                Household,
                Body<NewRecipe>($$"""{"title":"x","tags":{{tags}}}"""),
                CancellationToken.None
            );

        var problem = (ProblemDetails)((ObjectResult)refused.Result!).Value!;
        await Assert.That(StatusOf(refused)).IsEqualTo(StatusCodes.Status400BadRequest);
        await Assert.That(problem.Type).IsEqualTo("urn:kungfood:problem:recipe-tag-invalid");
        await Assert.That(problem.Extensions["field"]).IsEqualTo(field);
        await Assert.That(problem.Extensions["reason"]).IsEqualTo(reason);
    }

    [Test]
    public async Task A_tag_over_forty_characters_and_a_twenty_first_tag_are_refused_with_their_reasons()
    {
        using var site = Site();
        var recipes = Recipes(site);
        var tooLong = JsonSerializer.Serialize(
            new { title = "x", tags = new[] { new string('t', 41) } }
        );
        var tooMany = JsonSerializer.Serialize(
            new { title = "x", tags = Enumerable.Range(0, 21).Select(i => $"tag {i}") }
        );

        var long_ = await recipes.Create(
            Household,
            Body<NewRecipe>(tooLong),
            CancellationToken.None
        );
        var many = await recipes.Create(
            Household,
            Body<NewRecipe>(tooMany),
            CancellationToken.None
        );

        var longProblem = (ProblemDetails)((ObjectResult)long_.Result!).Value!;
        var manyProblem = (ProblemDetails)((ObjectResult)many.Result!).Value!;
        await Assert.That(longProblem.Extensions["reason"]).IsEqualTo("too-long");
        await Assert.That(manyProblem.Extensions["reason"]).IsEqualTo("too-many");
        await Assert.That(manyProblem.Extensions["field"]).IsEqualTo("tags");
    }

    [Test]
    public async Task The_list_carries_each_recipe_s_tags_and_filters_by_every_tag_given()
    {
        using var site = Site();
        var recipes = Recipes(site);
        await Make(recipes, """{"title":"Chili","tags":["Weeknight","vegetarian"]}""");
        await Make(recipes, """{"title":"Stew","tags":["weeknight"]}""");
        await Make(recipes, """{"title":"Toast"}""");

        var all = ListOf(await recipes.List(Household, null, null, CancellationToken.None));
        var one = ListOf(
            await recipes.List(Household, null, ["WEEKNIGHT"], CancellationToken.None)
        );
        var two = ListOf(
            await recipes.List(Household, null, ["weeknight", "Vegetarian"], CancellationToken.None)
        );

        await Assert.That(all.Select(i => i.Tags.Count).Sum()).IsEqualTo(3);
        await Assert.That(all.Single(i => i.Title == "Toast").Tags).IsEmpty();
        await Assert
            .That(JsonSerializer.Serialize(all.Single(i => i.Title == "Toast"), Json))
            .Contains("\"tags\":[]");
        await Assert.That(one.Count).IsEqualTo(2);
        await Assert.That(two.Select(i => i.Title)).IsEquivalentTo(["Chili"]);
    }

    [Test]
    public async Task A_filter_runs_with_a_search_within_the_filtered_recipes_and_a_tag_match_is_told()
    {
        using var site = Site();
        var recipes = Recipes(site);
        await Make(recipes, """{"title":"Lentil Chili","tags":["weeknight"]}""");
        await Make(recipes, """{"title":"Lentil Stew","tags":["weekend"]}""");
        await Make(recipes, """{"title":"Barley Soup","tags":["freezes well"]}""");

        var within = ListOf(
            await recipes.List(Household, "lentil", ["weeknight"], CancellationToken.None)
        );
        var byTag = ListOf(await recipes.List(Household, "freezes", null, CancellationToken.None));

        await Assert.That(within.Select(i => i.Title)).IsEquivalentTo(["Lentil Chili"]);
        await Assert
            .That(byTag.Single().Match)
            .IsEqualTo(new RecipeMatchDetail(RecipeMatchKind.Tag, "freezes well"));
        await Assert
            .That(JsonSerializer.Serialize(byTag.Single(), Json))
            .Contains("\"match\":{\"kind\":\"Tag\",\"text\":\"freezes well\"}");
    }

    [Test]
    public async Task More_than_ten_tag_filters_are_the_recipe_tag_filter_too_many_problem()
    {
        using var site = Site();
        var recipes = Recipes(site);

        var refused = await recipes.List(
            Household,
            null,
            [.. Enumerable.Range(0, 11).Select(i => $"t{i}")],
            CancellationToken.None
        );
        var allowed = await recipes.List(
            Household,
            null,
            [.. Enumerable.Range(0, 10).Select(i => $"t{i}")],
            CancellationToken.None
        );

        var problem = (ProblemDetails)((ObjectResult)refused.Result!).Value!;
        await Assert.That(StatusOf(refused)).IsEqualTo(StatusCodes.Status400BadRequest);
        await Assert
            .That(problem.Type)
            .IsEqualTo("urn:kungfood:problem:recipe-tag-filter-too-many");
        await Assert.That(StatusOf(allowed)).IsEqualTo(StatusCodes.Status200OK);
    }

    [Test]
    public async Task The_tags_endpoint_lists_label_and_count_most_used_first()
    {
        using var site = Site();
        var recipes = Recipes(site);
        await Make(recipes, """{"title":"A","tags":["vegetarian","weeknight"]}""");
        await Make(recipes, """{"title":"B","tags":["Vegetarian"]}""");

        var tags = await recipes.ListTags(Household, CancellationToken.None);

        var items = (IReadOnlyList<RecipeTagItem>)((ObjectResult)tags.Result!).Value!;
        await Assert.That(StatusOf(tags)).IsEqualTo(StatusCodes.Status200OK);
        await Assert
            .That(string.Join(", ", items.Select(t => $"{t.Label} {t.Count}")))
            .IsEqualTo("Vegetarian 2, weeknight 1");
        await Assert
            .That(JsonSerializer.Serialize(items[0], Json))
            .IsEqualTo("{\"label\":\"Vegetarian\",\"count\":2}");
    }

    [Test]
    public async Task The_tags_route_is_its_own_action_and_not_a_recipe_id()
    {
        using var site = Site();
        var pattern = "api/households/{householdId:guid}/recipes/tags";

        var action = site
            .Services.GetRequiredService<EndpointDataSource>()
            .Endpoints.OfType<RouteEndpoint>()
            .Single(e => e.RoutePattern.RawText == pattern)
            .Metadata.GetMetadata<ControllerActionDescriptor>()!;
        using var client = site.CreateClient();
        var signedOut = await client.GetAsync($"/api/households/{Guid.NewGuid()}/recipes/tags");

        await Assert.That(action.ActionName).IsEqualTo("ListTags");
        await Assert.That(signedOut.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task A_tag_change_in_the_history_is_told_with_its_own_kinds()
    {
        var added = new Domain.Recipes.TagAdded("weeknight").ToDetail();
        var removed = new Domain.Recipes.TagRemoved("spicy").ToDetail();

        await Assert.That(added.Kind).IsEqualTo(RecipeChangeKind.TagAdded);
        await Assert.That(added.Tag).IsEqualTo("weeknight");
        await Assert.That(removed.Kind).IsEqualTo(RecipeChangeKind.TagRemoved);
        await Assert.That(removed.Tag).IsEqualTo("spicy");
    }

    [Test]
    public async Task An_import_draft_gives_the_tags_the_page_offers()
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
                    Keywords = ["weeknight, one pot"],
                    Categories = ["Dinner"],
                    Method = ExtractedMethod.JsonLd,
                }
            )
        );

        var draft = import.ToDetail().Draft!;

        await Assert
            .That(string.Join("|", draft.SuggestedTags!))
            .IsEqualTo("weeknight|one pot|Dinner");
    }

    private static async Task Make(LiveRecipesController recipes, string body) =>
        await Assert
            .That(
                StatusOf(
                    await recipes.Create(Household, Body<NewRecipe>(body), CancellationToken.None)
                )
            )
            .IsEqualTo(StatusCodes.Status201Created);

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

    private static IReadOnlyList<RecipeListItem> ListOf(
        ActionResult<IReadOnlyList<RecipeListItem>> result
    ) => (IReadOnlyList<RecipeListItem>)((ObjectResult)result.Result!).Value!;

    private static T ValueOf<T>(ActionResult<T> result) =>
        ((ObjectResult)result.Result!).Value is ProblemDetails problem
            ? throw new InvalidOperationException($"{problem.Status}: {problem.Detail}")
            : (T)((ObjectResult)result.Result!).Value!;

    private static int StatusOf<T>(ActionResult<T> result) =>
        ((ObjectResult)result.Result!).StatusCode ?? StatusCodes.Status200OK;
}
