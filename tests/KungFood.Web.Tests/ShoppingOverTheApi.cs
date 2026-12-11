using System.Net;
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
using LiveShoppingController = KungFood.Web.Controllers.ShoppingController;

namespace KungFood.Web.Tests;

// The real controllers and handlers behind the API host, with recipes and the shopping list held in memory.
public class ShoppingOverTheApi
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly Guid Household = Guid.NewGuid();
    private static readonly Guid Elsewhere = Guid.NewGuid();
    private static readonly Guid Account = Guid.NewGuid();

    [Test]
    public async Task A_list_nobody_used_reads_as_an_empty_200()
    {
        using var site = Site();

        var read = await Shopping(site).Get(Household, CancellationToken.None);

        await Assert.That(StatusOf(read)).IsEqualTo(StatusCodes.Status200OK);
        await Assert
            .That(JsonSerializer.Serialize(ValueOf(read), Json))
            .IsEqualTo("""{"aisles":[],"version":0}""");
    }

    [Test]
    public async Task Putting_two_recipes_on_the_list_merges_the_flour_into_one_estimated_item_in_grams()
    {
        using var site = Site();
        var bread = await MakeRecipe(site, "Bread", Line("200 g flour", 200, "g", "flour"));
        var cake = await MakeRecipe(
            site,
            "Cake",
            Line("1 cup all-purpose flour", 1, "cup", "all-purpose flour")
        );

        await AddRecipe(site, bread, "{}");
        var added = await Shopping(site)
            .AddRecipe(
                Household,
                cake,
                Body<AddRecipeToShoppingListRequest>("{}"),
                CancellationToken.None
            );

        var list = ValueOf(added);
        var aisle = list.Aisles.Single();
        var flour = aisle.Items.Single();
        await Assert.That(StatusOf(added)).IsEqualTo(StatusCodes.Status200OK);
        await Assert.That(aisle.Aisle).IsEqualTo("BakingAndSweeteners");
        await Assert
            .That(
                JsonSerializer.Serialize(flour with { Id = Guid.Empty, Contributions = [] }, Json)
            )
            .IsEqualTo(
                """{"id":"00000000-0000-0000-0000-000000000000","text":"Flour","checked":false,"amount":{"parts":[{"quantity":{"numerator":325,"denominator":1},"unit":"g"}],"estimate":true,"source":"usda"},"contributions":[],"foodId":"flour"}"""
            );
        await Assert
            .That(flour.Contributions.Select(c => c.RecipeTitle!))
            .IsEquivalentTo(["Bread", "Cake"]);
    }

    [Test]
    public async Task A_contribution_shows_its_exact_scaled_amount_the_scale_and_the_recipe()
    {
        using var site = Site();
        var pancakes = await MakeRecipe(
            site,
            "Pancakes",
            Line("1/3 cup milk", 1, "cup", "milk", denominator: 3)
        );

        var added = await AddRecipe(
            site,
            pancakes,
            """{"scale":{"numerator":3,"denominator":2}}"""
        );

        var contribution = ValueOf(added).Aisles.Single().Items.Single().Contributions.Single();
        await Assert
            .That(
                JsonSerializer.Serialize(
                    contribution with
                    {
                        Id = Guid.Empty,
                        RecipeId = null,
                    },
                    Json
                )
            )
            .IsEqualTo(
                """{"id":"00000000-0000-0000-0000-000000000000","lineText":"1/3 cup milk","scale":{"numerator":3,"denominator":2},"recipeTitle":"Pancakes","quantity":{"numerator":1,"denominator":2},"unit":"cup"}"""
            );
        await Assert.That(contribution.RecipeId).IsEqualTo(pancakes);
    }

    [Test]
    public async Task Removing_a_recipe_takes_its_share_and_a_recipe_that_is_not_on_the_list_is_a_404()
    {
        using var site = Site();
        var bread = await MakeRecipe(site, "Bread", Line("200 g flour", 200, "g", "flour"));
        var cake = await MakeRecipe(
            site,
            "Cake",
            Line("1 cup all-purpose flour", 1, "cup", "all-purpose flour")
        );
        await AddRecipe(site, bread, "{}");
        await AddRecipe(site, cake, "{}");

        var removed = await Shopping(site).RemoveRecipe(Household, bread, CancellationToken.None);
        var again = await Shopping(site).RemoveRecipe(Household, bread, CancellationToken.None);

        var flour = ValueOf(removed).Aisles.Single().Items.Single();
        await Assert.That(flour.Contributions.Select(c => c.RecipeTitle!)).IsEquivalentTo(["Cake"]);
        await Assert.That(flour.Amount.Estimate).IsFalse();
        await Assert.That(StatusOf(again)).IsEqualTo(StatusCodes.Status404NotFound);
        await Assert
            .That(ProblemOf(again).Type)
            .IsEqualTo("urn:kungfood:problem:recipe-not-on-shopping-list");
    }

    [Test]
    public async Task An_item_added_by_hand_is_listed_under_its_aisle_and_checked_and_cleared()
    {
        using var site = Site();

        var added = await Shopping(site)
            .AddItem(
                Household,
                Body<NewShoppingItem>("""{"text":"oat milk"}"""),
                CancellationToken.None
            );
        var item = ValueOf(added).Aisles.Single().Items.Single();
        var checkedOff = await Shopping(site)
            .SetChecked(
                Household,
                item.Id,
                Body<ShoppingItemChecked>("""{"checked":true}"""),
                CancellationToken.None
            );
        var read = await Shopping(site).Get(Household, CancellationToken.None);
        var cleared = await Shopping(site).ClearChecked(Household, CancellationToken.None);

        await Assert.That(ValueOf(added).Aisles.Single().Aisle).IsEqualTo("Beverages");
        await Assert.That(item.Text).IsEqualTo("Oat milk");
        await Assert.That(ValueOf(checkedOff).Aisles.Single().Items.Single().Checked).IsTrue();
        await Assert.That(ValueOf(read).Aisles.Single().Items.Single().Checked).IsTrue();
        await Assert.That(ValueOf(cleared).Aisles).IsEmpty();
    }

    [Test]
    public async Task An_item_added_twice_with_the_same_id_is_one_item_and_the_second_answer_is_the_same_list()
    {
        using var site = Site();
        var id = Guid.NewGuid();
        var body = $$"""{"text":"oat milk","id":"{{id}}"}""";

        var first = await Shopping(site)
            .AddItem(Household, Body<NewShoppingItem>(body), CancellationToken.None);
        var again = await Shopping(site)
            .AddItem(Household, Body<NewShoppingItem>(body), CancellationToken.None);

        await Assert.That(StatusOf(again)).IsEqualTo(StatusCodes.Status200OK);
        await Assert.That(ValueOf(again).Aisles.Single().Items.Single().Id).IsEqualTo(id);
        await Assert.That(ValueOf(again).Version).IsEqualTo(ValueOf(first).Version);
    }

    [Test]
    public async Task An_item_added_without_an_id_still_gets_one_from_the_server()
    {
        using var site = Site();

        var added = await Shopping(site)
            .AddItem(
                Household,
                Body<NewShoppingItem>("""{"text":"oat milk"}"""),
                CancellationToken.None
            );

        await Assert
            .That(ValueOf(added).Aisles.Single().Items.Single().Id)
            .IsNotEqualTo(Guid.Empty);
    }

    [Test]
    public async Task An_id_that_is_not_a_guid_is_a_400_with_its_own_problem()
    {
        using var site = Site();

        var added = await Shopping(site)
            .AddItem(
                Household,
                Body<NewShoppingItem>("""{"text":"oat milk","id":"nope"}"""),
                CancellationToken.None
            );
        var read = await Shopping(site).Get(Household, CancellationToken.None);

        await Assert.That(StatusOf(added)).IsEqualTo(StatusCodes.Status400BadRequest);
        await Assert
            .That(ProblemOf(added).Type)
            .IsEqualTo("urn:kungfood:problem:shopping-item-id-invalid");
        await Assert.That(ValueOf(read).Aisles).IsEmpty();
    }

    [Test]
    public async Task An_item_the_catalogue_does_not_know_is_in_an_aisle_with_no_name_after_the_others()
    {
        using var site = Site();
        await Shopping(site)
            .AddItem(
                Household,
                Body<NewShoppingItem>("""{"text":"unicorn glitter"}"""),
                CancellationToken.None
            );

        var added = await Shopping(site)
            .AddItem(
                Household,
                Body<NewShoppingItem>("""{"text":"oat milk"}"""),
                CancellationToken.None
            );

        var aisles = ValueOf(added).Aisles;
        await Assert
            .That(aisles.Select(a => a.Aisle ?? "none"))
            .IsEquivalentTo(["Beverages", "none"]);
        await Assert.That(aisles[^1].Items.Single().FoodId).IsNull();
        await Assert.That(JsonSerializer.Serialize(aisles[^1], Json)).DoesNotContain("\"aisle\"");
    }

    [Test]
    public async Task Deleting_an_item_is_a_200_and_a_second_delete_is_a_404()
    {
        using var site = Site();
        var added = await Shopping(site)
            .AddItem(
                Household,
                Body<NewShoppingItem>("""{"text":"2 lemons"}"""),
                CancellationToken.None
            );
        var item = ValueOf(added).Aisles.Single().Items.Single();

        var deleted = await Shopping(site).DeleteItem(Household, item.Id, CancellationToken.None);
        var again = await Shopping(site).DeleteItem(Household, item.Id, CancellationToken.None);

        await Assert.That(ValueOf(deleted).Aisles).IsEmpty();
        await Assert.That(StatusOf(again)).IsEqualTo(StatusCodes.Status404NotFound);
        await Assert
            .That(ProblemOf(again).Type)
            .IsEqualTo("urn:kungfood:problem:no-such-shopping-item");
    }

    [Test]
    [Arguments("""{"text":""}""", "missing")]
    [Arguments("""{}""", "missing")]
    public async Task Text_that_is_missing_is_a_400_with_its_reason(string body, string reason)
    {
        using var site = Site();

        var added = await Shopping(site)
            .AddItem(Household, Body<NewShoppingItem>(body), CancellationToken.None);

        await Assert.That(StatusOf(added)).IsEqualTo(StatusCodes.Status400BadRequest);
        await Assert
            .That(ProblemOf(added).Type)
            .IsEqualTo("urn:kungfood:problem:shopping-text-invalid");
        await Assert.That(ProblemOf(added).Extensions["reason"]).IsEqualTo(reason);
    }

    [Test]
    public async Task A_scale_that_is_not_above_zero_is_a_400_and_adds_nothing()
    {
        using var site = Site();
        var bread = await MakeRecipe(site, "Bread", Line("200 g flour", 200, "g", "flour"));

        var added = await AddRecipe(site, bread, """{"scale":{"numerator":0,"denominator":1}}""");

        await Assert.That(StatusOf(added)).IsEqualTo(StatusCodes.Status400BadRequest);
        await Assert
            .That(ProblemOf(added).Type)
            .IsEqualTo("urn:kungfood:problem:shopping-scale-invalid");
        await Assert
            .That(ValueOf(await Shopping(site).Get(Household, CancellationToken.None)).Aisles)
            .IsEmpty();
    }

    [Test]
    public async Task A_recipe_that_is_not_in_the_household_is_a_404()
    {
        using var site = Site();

        var added = await AddRecipe(site, Guid.NewGuid(), "{}");

        await Assert.That(StatusOf(added)).IsEqualTo(StatusCodes.Status404NotFound);
        await Assert.That(ProblemOf(added).Type).IsEqualTo("urn:kungfood:problem:no-such-recipe");
    }

    [Test]
    public async Task Another_household_neither_reads_nor_changes_the_list()
    {
        using var site = Site();
        var bread = await MakeRecipe(site, "Bread", Line("200 g flour", 200, "g", "flour"));
        var ours = await AddRecipe(site, bread, "{}");
        var item = ValueOf(ours).Aisles.Single().Items.Single();
        var theirs = Shopping(site, Elsewhere);

        var read = await theirs.Get(Elsewhere, CancellationToken.None);
        var added = await theirs.AddRecipe(
            Elsewhere,
            bread,
            Body<AddRecipeToShoppingListRequest>("{}"),
            CancellationToken.None
        );
        var checkedOff = await theirs.SetChecked(
            Elsewhere,
            item.Id,
            Body<ShoppingItemChecked>("""{"checked":true}"""),
            CancellationToken.None
        );
        var deleted = await theirs.DeleteItem(Elsewhere, item.Id, CancellationToken.None);
        var removed = await theirs.RemoveRecipe(Elsewhere, bread, CancellationToken.None);

        await Assert.That(ValueOf(read).Aisles).IsEmpty();
        await Assert.That(StatusOf(added)).IsEqualTo(StatusCodes.Status404NotFound);
        await Assert.That(StatusOf(checkedOff)).IsEqualTo(StatusCodes.Status404NotFound);
        await Assert.That(StatusOf(deleted)).IsEqualTo(StatusCodes.Status404NotFound);
        await Assert.That(StatusOf(removed)).IsEqualTo(StatusCodes.Status404NotFound);
        var kept = ValueOf(await Shopping(site).Get(Household, CancellationToken.None))
            .Aisles.Single()
            .Items.Single();
        await Assert.That(kept.Checked).IsFalse();
    }

    [Test]
    [Arguments("GET", "")]
    [Arguments("PUT", "/recipes/{id}")]
    [Arguments("DELETE", "/recipes/{id}")]
    [Arguments("POST", "/items")]
    [Arguments("PUT", "/items/{id}/checked")]
    [Arguments("DELETE", "/items/{id}")]
    [Arguments("DELETE", "/checked")]
    public async Task Every_shopping_list_endpoint_refuses_a_signed_out_request(
        string method,
        string path
    )
    {
        using var site = new BuiltSite();
        using var client = site.CreateClient();
        var request = new HttpRequestMessage(
            new HttpMethod(method),
            $"/api/households/{Guid.NewGuid()}/shopping-list{path.Replace("{id}", Guid.NewGuid().ToString())}"
        );
        request.Headers.Add("X-KF-Request", "1");

        var response = await client.SendAsync(request);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }

    private static object Line(
        string text,
        long amount,
        string unit,
        string food,
        long denominator = 1
    ) =>
        new
        {
            text,
            quantity = new { numerator = amount, denominator },
            unit,
            food,
        };

    private static async Task<Guid> MakeRecipe(
        WebApplicationFactory<Program> site,
        string title,
        params object[] lines
    )
    {
        var created = await Recipes(site)
            .Create(
                Household,
                Body<NewRecipe>(
                    JsonSerializer.Serialize(
                        new { title, ingredientGroups = new[] { new { lines } } },
                        Json
                    )
                ),
                CancellationToken.None
            );
        return ((RecipeDetail)((ObjectResult)created.Result!).Value!).Id;
    }

    private static Task<ActionResult<ShoppingListDetail>> AddRecipe(
        WebApplicationFactory<Program> site,
        Guid recipe,
        string body
    ) =>
        Shopping(site)
            .AddRecipe(
                Household,
                recipe,
                Body<AddRecipeToShoppingListRequest>(body),
                CancellationToken.None
            );

    private static WebApplicationFactory<Program> Site() =>
        new BuiltSite().WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IRecipeRepository>();
                services.AddSingleton<IRecipeRepository, InMemoryRecipes>();
                services.RemoveAll<IRecipePhotoRepository>();
                services.AddSingleton<IRecipePhotoRepository, InMemoryRecipePhotoRepository>();
                services.RemoveAll<IImportRepository>();
                services.AddSingleton<IImportRepository, InMemoryImports>();
                services.RemoveAll<IShoppingListRepository>();
                services.AddSingleton<IShoppingListRepository, InMemoryShoppingListRepository>();
            })
        );

    private static DefaultHttpContext HttpOf(WebApplicationFactory<Program> site, Guid household)
    {
        var http = new DefaultHttpContext
        {
            RequestServices = site.Services.CreateScope().ServiceProvider,
        };
        http.Features.Set(new CallerFeature(new Caller(Account, household)));
        return http;
    }

    private static LiveShoppingController Shopping(
        WebApplicationFactory<Program> site,
        Guid? household = null
    )
    {
        var http = HttpOf(site, household ?? Household);
        return new LiveShoppingController(http.RequestServices.GetRequiredService<IMessageBus>())
        {
            ControllerContext = new ControllerContext { HttpContext = http },
        };
    }

    private static LiveRecipesController Recipes(WebApplicationFactory<Program> site)
    {
        var http = HttpOf(site, Household);
        return new LiveRecipesController(http.RequestServices.GetRequiredService<IMessageBus>())
        {
            ControllerContext = new ControllerContext { HttpContext = http },
        };
    }

    private static T Body<T>(string json) => JsonSerializer.Deserialize<T>(json, Json)!;

    private static ProblemDetails ProblemOf(ActionResult<ShoppingListDetail> result) =>
        (ProblemDetails)((ObjectResult)result.Result!).Value!;

    private static ShoppingListDetail ValueOf(ActionResult<ShoppingListDetail> result) =>
        ((ObjectResult)result.Result!).Value is ProblemDetails problem
            ? throw new InvalidOperationException($"{problem.Status}: {problem.Detail}")
            : (ShoppingListDetail)((ObjectResult)result.Result!).Value!;

    private static int StatusOf(ActionResult<ShoppingListDetail> result) =>
        ((ObjectResult)result.Result!).StatusCode ?? StatusCodes.Status200OK;
}
