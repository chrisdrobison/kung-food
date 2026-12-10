using System.Text.Json;
using KungFood.Contracts;
using KungFood.Domain.Households;
using KungFood.Repositories;
using KungFood.Testing;
using KungFood.Web.Auth;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Wolverine;
using LiveRecipesController = KungFood.Web.Controllers.RecipesController;

namespace KungFood.Web.Tests;

// The real controller and handlers behind the API host, with the recipes held in memory.
public class SearchingRecipesOverTheApi
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly Guid Household = Guid.NewGuid();

    private const string Stew = """
        {"title":"Smoky Lentil Stew"}
        """;

    private const string Soup = """
        {"title":"Barley Soup","ingredientGroups":[{"lines":[{"text":"2 cups red lentils"}]}]}
        """;

    [Test]
    public async Task Without_q_the_list_is_every_recipe_and_leaves_match_off_the_wire()
    {
        using var site = Site();
        var recipes = Recipes(site);
        await Create(recipes, Stew);
        await Create(recipes, Soup);

        var listed = await recipes.List(Household, null, null, CancellationToken.None);

        await Assert.That(StatusOf(listed)).IsEqualTo(StatusCodes.Status200OK);
        await Assert.That(ValueOf(listed).Count).IsEqualTo(2);
        await Assert.That(JsonSerializer.Serialize(ValueOf(listed), Json)).DoesNotContain("match");
    }

    [Test]
    public async Task With_q_the_matches_come_with_where_they_matched_and_none_for_the_title()
    {
        using var site = Site();
        var recipes = Recipes(site);
        await Create(recipes, Stew);
        await Create(recipes, Soup);

        var listed = await recipes.List(Household, " lentil ", null, CancellationToken.None);

        var items = ValueOf(listed);
        await Assert
            .That(items.Select(i => i.Title))
            .IsEquivalentTo(["Smoky Lentil Stew", "Barley Soup"]);
        await Assert.That(items.Single(i => i.Title == "Smoky Lentil Stew").Match).IsNull();
        await Assert
            .That(items.Single(i => i.Title == "Barley Soup").Match)
            .IsEqualTo(new RecipeMatchDetail(RecipeMatchKind.Ingredient, "2 cups red lentils"));
        var written = JsonSerializer.Serialize(items, Json);
        await Assert
            .That(written)
            .Contains("\"match\":{\"kind\":\"Ingredient\",\"text\":\"2 cups red lentils\"}");
    }

    [Test]
    public async Task A_q_that_matches_nothing_is_an_empty_list()
    {
        using var site = Site();
        var recipes = Recipes(site);
        await Create(recipes, Stew);

        var listed = await recipes.List(Household, "pancakes", null, CancellationToken.None);

        await Assert.That(StatusOf(listed)).IsEqualTo(StatusCodes.Status200OK);
        await Assert.That(ValueOf(listed)).IsEmpty();
    }

    [Test]
    public async Task A_q_of_more_than_200_characters_is_the_recipe_search_too_long_problem()
    {
        using var site = Site();
        var recipes = Recipes(site);

        var listed = await recipes.List(
            Household,
            new string('a', 201),
            null,
            CancellationToken.None
        );

        var problem = (ProblemDetails)((ObjectResult)listed.Result!).Value!;
        await Assert.That(StatusOf(listed)).IsEqualTo(StatusCodes.Status400BadRequest);
        await Assert.That(problem.Type).IsEqualTo("urn:kungfood:problem:recipe-search-too-long");
    }

    private static async Task Create(LiveRecipesController recipes, string body)
    {
        var created = await recipes.Create(
            Household,
            JsonSerializer.Deserialize<NewRecipe>(body, Json)!,
            CancellationToken.None
        );
        await Assert.That(StatusOf(created)).IsEqualTo(StatusCodes.Status201Created);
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

    private static IReadOnlyList<RecipeListItem> ValueOf(
        ActionResult<IReadOnlyList<RecipeListItem>> result
    ) => (IReadOnlyList<RecipeListItem>)((ObjectResult)result.Result!).Value!;

    private static int StatusOf<T>(ActionResult<T> result) =>
        ((ObjectResult)result.Result!).StatusCode ?? StatusCodes.Status200OK;
}
