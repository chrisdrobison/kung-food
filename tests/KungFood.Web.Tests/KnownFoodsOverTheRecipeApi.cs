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

public class KnownFoodsOverTheRecipeApi
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly Guid Household = Guid.NewGuid();

    [Test]
    public async Task A_line_with_a_known_food_carries_it_and_a_line_without_has_none()
    {
        using var site = Site();
        var recipes = Recipes(site);

        var created = ValueOf(
            await recipes.Create(
                Household,
                Body(
                    """{"title":"Salad","ingredientGroups":[{"lines":[{"text":"2 green onions, sliced"},{"text":"2 tbsp dragon scales"}]}]}"""
                ),
                CancellationToken.None
            )
        );
        var read = ValueOf(await recipes.Get(Household, created.Id, CancellationToken.None));

        var lines = read.IngredientGroups![0].Lines;
        await Assert
            .That(lines[0].KnownFood)
            .IsEqualTo(new KnownFoodDetail("green-onion", "Green onion", "Vegetable", "Produce"));
        await Assert.That(lines[1].KnownFood).IsNull();
        await Assert
            .That(JsonSerializer.Serialize(lines[0], Json))
            .Contains("\"knownFood\":{\"id\":\"green-onion\"");
    }

    [Test]
    public async Task A_line_with_a_known_food_and_a_fitting_amount_carries_an_estimated_weight()
    {
        using var site = Site();
        var recipes = Recipes(site);

        var created = ValueOf(
            await recipes.Create(
                Household,
                Body(
                    """{"title":"Bread","ingredientGroups":[{"lines":[{"text":"2 cups all-purpose flour","quantity":{"numerator":2,"denominator":1},"unit":"cup","food":"all-purpose flour"},{"text":"2 tbsp dragon scales","quantity":{"numerator":2,"denominator":1},"unit":"tbsp","food":"dragon scales"}]}]}"""
                ),
                CancellationToken.None
            )
        );
        var read = ValueOf(await recipes.Get(Household, created.Id, CancellationToken.None));

        var lines = read.IngredientGroups![0].Lines;
        await Assert
            .That(lines[0].Weight)
            .IsEqualTo(new IngredientWeightDetail(new Fraction(250, 1), null, "usda", true));
        await Assert.That(lines[1].Weight).IsNull();
        await Assert
            .That(JsonSerializer.Serialize(lines[0].Weight, Json))
            .Contains("\"source\":\"usda\"")
            .And.Contains("\"estimate\":true");
    }

    private static WebApplicationFactory<Program> Site() =>
        new BuiltSite().WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IRecipeRepository>();
                services.AddSingleton<IRecipeRepository, InMemoryRecipeRepository>();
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

    private static NewRecipe Body(string json) =>
        JsonSerializer.Deserialize<NewRecipe>(json, Json)!;

    private static RecipeDetail ValueOf(ActionResult<RecipeDetail> result) =>
        ((ObjectResult)result.Result!).Value is ProblemDetails problem
            ? throw new InvalidOperationException($"{problem.Status}: {problem.Detail}")
            : (RecipeDetail)((ObjectResult)result.Result!).Value!;
}
