using System.Text.Json;
using KungFood.Contracts;
using KungFood.Domain.Households;
using KungFood.Repositories;
using KungFood.Testing;
using KungFood.Web.Auth;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Wolverine;
using LiveRecipesController = KungFood.Web.Controllers.RecipesController;

namespace KungFood.Web.Tests;

// The real controller and handlers behind the API host, with the recipes held in memory.
public class StepLinksOverTheRecipeApi
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly Guid Household = Guid.NewGuid();

    [Test]
    public async Task A_step_links_a_line_named_by_a_ref_and_reads_back_with_the_line_id()
    {
        using var site = Site();
        var recipes = Recipes(site);

        var created = await recipes.Create(
            Household,
            Body<NewRecipe>(
                """
                {"title":"Pancakes",
                 "ingredientGroups":[{"lines":[{"text":"2 eggs","ref":"eggs"}]}],
                 "stepGroups":[{"steps":[{"text":"Whisk the eggs.","links":[{"lineRef":"eggs","start":10,"length":4}]}]}]}
                """
            ),
            CancellationToken.None
        );

        var detail = ValueOf<RecipeDetail>(created);
        var eggs = detail.IngredientGroups[0].Lines[0].Id;
        await Assert.That(StatusOf(created)).IsEqualTo(StatusCodes.Status201Created);
        await Assert
            .That(detail.StepGroups[0].Steps[0].Links)
            .IsEquivalentTo([new IngredientLinkDetail(eggs, 10, 4)]);
        var written = JsonSerializer.Serialize(detail, Json);
        await Assert
            .That(written)
            .Contains("\"links\":[{\"lineId\":\"" + eggs + "\",\"start\":10,\"length\":4}]");
    }

    [Test]
    public async Task A_step_without_links_reads_back_with_an_empty_links_array()
    {
        using var site = Site();
        var recipes = Recipes(site);

        var created = await recipes.Create(
            Household,
            Body<NewRecipe>(
                """{"title":"Toast","stepGroups":[{"steps":[{"text":"Toast it."}]}]}"""
            ),
            CancellationToken.None
        );

        await Assert
            .That(JsonSerializer.Serialize(ValueOf<RecipeDetail>(created), Json))
            .Contains("\"links\":[]");
    }

    [Test]
    public async Task A_link_to_a_line_of_another_recipe_is_refused_with_a_400_naming_the_field()
    {
        using var site = Site();
        var recipes = Recipes(site);
        var pancakes = ValueOf<RecipeDetail>(
            await recipes.Create(
                Household,
                Body<NewRecipe>(
                    """{"title":"Pancakes","stepGroups":[{"steps":[{"text":"Whisk the eggs."}]}]}"""
                ),
                CancellationToken.None
            )
        );
        var waffles = ValueOf<RecipeDetail>(
            await recipes.Create(
                Household,
                Body<NewRecipe>(
                    """{"title":"Waffles","ingredientGroups":[{"lines":[{"text":"1 cup batter"}]}]}"""
                ),
                CancellationToken.None
            )
        );
        var foreign = waffles.IngredientGroups[0].Lines[0].Id;

        var refused = await recipes.Update(
            Household,
            pancakes.Id,
            Body<UpdatedRecipe>(
                $$"""
                {"version":1,"title":"Pancakes",
                 "stepGroups":[{"id":"{{pancakes.StepGroups[
                    0
                ].Id}}","steps":[{"id":"{{pancakes.StepGroups[0].Steps[
                    0
                ].Id}}","text":"Whisk the eggs.",
                   "links":[{"lineId":"{{foreign}}","start":10,"length":4}]}]}]}
                """
            ),
            CancellationToken.None
        );

        var problem = (ProblemDetails)((ObjectResult)refused.Result!).Value!;
        await Assert.That(StatusOf(refused)).IsEqualTo(StatusCodes.Status400BadRequest);
        await Assert
            .That(problem.Extensions["field"])
            .IsEqualTo("stepGroups[0].steps[0].links[0].lineId");
        await Assert.That(problem.Type).IsEqualTo("urn:kungfood:problem:recipe-invalid");
    }

    private static WebApplicationFactory<Program> Site() =>
        new BuiltSite().WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IRecipeRepository>();
                services.AddSingleton<IRecipeRepository, InMemoryRecipeRepository>();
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

    private static T ValueOf<T>(ActionResult<T> result) => (T)((ObjectResult)result.Result!).Value!;

    private static int StatusOf<T>(ActionResult<T> result) =>
        ((ObjectResult)result.Result!).StatusCode ?? StatusCodes.Status200OK;
}
