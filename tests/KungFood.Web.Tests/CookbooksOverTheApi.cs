using System.Net;
using System.Text.Json;
using KungFood.Contracts;
using KungFood.Domain.Households;
using KungFood.Domain.Recipes;
using KungFood.Repositories;
using KungFood.Testing;
using KungFood.Web.Auth;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Wolverine;
using LiveCookbooksController = KungFood.Web.Controllers.CookbooksController;
using LiveRecipesController = KungFood.Web.Controllers.RecipesController;

namespace KungFood.Web.Tests;

// The real controllers and handlers behind the API host, with recipes and cookbooks held in memory.
public class CookbooksOverTheApi
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly Guid Household = Guid.NewGuid();
    private static readonly Guid Account = Guid.NewGuid();
    private static readonly Guid Elsewhere = Guid.NewGuid();

    [Test]
    public async Task Creating_a_cookbook_is_a_201_with_its_location_and_no_recipes_and_no_description_member_when_there_is_none()
    {
        using var site = Site();

        var created = await Cookbooks(site)
            .Create(
                Household,
                Body<NewCookbook>("""{"name":"  Week   nights "}"""),
                CancellationToken.None
            );

        var route = (CreatedAtRouteResult)created.Result!;
        var item = ValueOf<CookbookListItem>(created);
        await Assert.That(StatusOf(created)).IsEqualTo(StatusCodes.Status201Created);
        await Assert.That(route.RouteName).IsEqualTo("GetCookbook");
        await Assert.That(route.RouteValues!["cookbookId"]).IsEqualTo(item.Id);
        await Assert.That(item.Name).IsEqualTo("Week nights");
        await Assert.That(item.RecipeCount).IsEqualTo(0);
        await Assert
            .That(JsonSerializer.Serialize(item, Json))
            .IsEqualTo($$"""{"id":"{{item.Id}}","name":"Week nights","recipeCount":0}""");
    }

    [Test]
    public async Task The_list_has_each_cookbook_with_its_description_and_recipe_count_by_name()
    {
        using var site = Site();
        var cookbooks = Cookbooks(site);
        var pie = await MakeRecipe(site, "Pie");
        var holidays = await MakeCookbook(
            cookbooks,
            """{"name":"Holidays","description":"Big meals"}"""
        );
        await MakeCookbook(cookbooks, """{"name":"Weeknights"}""");
        await Assert
            .That(await cookbooks.AddRecipe(Household, holidays.Id, pie, CancellationToken.None))
            .IsTypeOf<NoContentResult>();

        var listed = ValueOf<IReadOnlyList<CookbookListItem>>(
            await cookbooks.List(Household, CancellationToken.None)
        );

        await Assert
            .That(JsonSerializer.Serialize(listed, Json))
            .IsEqualTo(
                $$"""[{"id":"{{holidays.Id}}","name":"Holidays","recipeCount":1,"description":"Big meals"},{"id":"{{listed[1].Id}}","name":"Weeknights","recipeCount":0}]"""
            );
    }

    [Test]
    public async Task Reading_a_cookbook_gives_its_recipes_in_its_order_shaped_as_the_recipe_list()
    {
        using var site = Site();
        var cookbooks = Cookbooks(site);
        var cookbook = await MakeCookbook(cookbooks, """{"name":"Weeknights"}""");
        var chili = await MakeRecipe(site, "Chili", "spicy");
        var beans = await MakeRecipe(site, "Beans");
        await cookbooks.AddRecipe(Household, cookbook.Id, chili, CancellationToken.None);
        await cookbooks.AddRecipe(Household, cookbook.Id, beans, CancellationToken.None);

        var read = ValueOf<CookbookDetail>(
            await cookbooks.Get(Household, cookbook.Id, CancellationToken.None)
        );

        await Assert.That(read.Recipes.Select(r => r.Id)).IsEquivalentTo([chili, beans]);
        await Assert.That(read.Recipes[0].Tags).IsEquivalentTo(["spicy"]);
        await Assert.That(read.Recipes[0].Title).IsEqualTo("Chili");
        await Assert
            .That(JsonSerializer.Serialize(read, Json))
            .StartsWith(
                $$"""{"id":"{{cookbook.Id}}","name":"Weeknights","recipes":[{"id":"{{chili}}","title":"Chili","""
            );
    }

    [Test]
    [Arguments("""{"name":""}""", "cookbook-name-invalid", "blank", 400)]
    [Arguments("""{"name":"   "}""", "cookbook-name-invalid", "blank", 400)]
    [Arguments("""{}""", "cookbook-name-invalid", "blank", 400)]
    public async Task A_blank_name_is_the_cookbook_name_invalid_problem_with_its_reason(
        string body,
        string slug,
        string reason,
        int status
    )
    {
        using var site = Site();

        var refused = await Cookbooks(site)
            .Create(Household, Body<NewCookbook>(body), CancellationToken.None);

        var problem = ProblemOf(refused);
        await Assert.That(StatusOf(refused)).IsEqualTo(status);
        await Assert.That(problem.Type).IsEqualTo($"urn:kungfood:problem:{slug}");
        await Assert.That(problem.Extensions["reason"]).IsEqualTo(reason);
    }

    [Test]
    public async Task A_name_over_eighty_characters_is_a_400_too_long_and_eighty_is_fine()
    {
        using var site = Site();
        var cookbooks = Cookbooks(site);

        var over = await cookbooks.Create(
            Household,
            Body<NewCookbook>($$"""{"name":"{{new string('n', 81)}}"}"""),
            CancellationToken.None
        );
        var edge = await cookbooks.Create(
            Household,
            Body<NewCookbook>($$"""{"name":"{{new string('n', 80)}}"}"""),
            CancellationToken.None
        );

        await Assert.That(StatusOf(over)).IsEqualTo(StatusCodes.Status400BadRequest);
        await Assert
            .That(ProblemOf(over).Type)
            .IsEqualTo("urn:kungfood:problem:cookbook-name-invalid");
        await Assert.That(ProblemOf(over).Extensions["reason"]).IsEqualTo("too-long");
        await Assert.That(StatusOf(edge)).IsEqualTo(StatusCodes.Status201Created);
    }

    [Test]
    public async Task A_description_over_five_hundred_characters_is_a_400()
    {
        using var site = Site();

        var refused = await Cookbooks(site)
            .Create(
                Household,
                Body<NewCookbook>($$"""{"name":"x","description":"{{new string('d', 501)}}"}"""),
                CancellationToken.None
            );

        await Assert.That(StatusOf(refused)).IsEqualTo(StatusCodes.Status400BadRequest);
        await Assert
            .That(ProblemOf(refused).Type)
            .IsEqualTo("urn:kungfood:problem:cookbook-description-too-long");
    }

    [Test]
    public async Task A_name_another_cookbook_has_ignoring_case_and_accents_is_a_409_on_create_and_on_rename()
    {
        using var site = Site();
        var cookbooks = Cookbooks(site);
        await MakeCookbook(cookbooks, """{"name":"Crème brûlée"}""");
        var other = await MakeCookbook(cookbooks, """{"name":"Other"}""");

        var created = await cookbooks.Create(
            Household,
            Body<NewCookbook>("""{"name":"CREME BRULEE"}"""),
            CancellationToken.None
        );
        var renamed = await cookbooks.Update(
            Household,
            other.Id,
            Body<CookbookChanges>("""{"name":"creme brulee"}"""),
            CancellationToken.None
        );
        var same = await cookbooks.Update(
            Household,
            other.Id,
            Body<CookbookChanges>("""{"name":"OTHER","description":"Mine"}"""),
            CancellationToken.None
        );

        foreach (var refused in new[] { created, renamed })
        {
            await Assert.That(StatusOf(refused)).IsEqualTo(StatusCodes.Status409Conflict);
            await Assert
                .That(ProblemOf(refused).Type)
                .IsEqualTo("urn:kungfood:problem:cookbook-name-taken");
        }
        var updated = ValueOf<CookbookListItem>(same);
        await Assert.That(updated.Name).IsEqualTo("OTHER");
        await Assert.That(updated.Description).IsEqualTo("Mine");
    }

    [Test]
    public async Task Adding_a_recipe_is_a_204_twice_and_a_recipe_or_cookbook_that_is_not_there_is_a_404()
    {
        using var site = Site();
        var cookbooks = Cookbooks(site);
        var cookbook = await MakeCookbook(cookbooks, """{"name":"Weeknights"}""");
        var pie = await MakeRecipe(site, "Pie");

        var first = await cookbooks.AddRecipe(Household, cookbook.Id, pie, CancellationToken.None);
        var second = await cookbooks.AddRecipe(Household, cookbook.Id, pie, CancellationToken.None);
        var noRecipe = await cookbooks.AddRecipe(
            Household,
            cookbook.Id,
            Guid.NewGuid(),
            CancellationToken.None
        );
        var noCookbook = await cookbooks.AddRecipe(
            Household,
            Guid.NewGuid(),
            pie,
            CancellationToken.None
        );

        await Assert.That(first).IsTypeOf<NoContentResult>();
        await Assert.That(second).IsTypeOf<NoContentResult>();
        await Assert.That(StatusOf(noRecipe)).IsEqualTo(StatusCodes.Status404NotFound);
        await Assert
            .That(ProblemOf(noRecipe).Type)
            .IsEqualTo("urn:kungfood:problem:no-such-recipe");
        await Assert.That(StatusOf(noCookbook)).IsEqualTo(StatusCodes.Status404NotFound);
        await Assert
            .That(ProblemOf(noCookbook).Type)
            .IsEqualTo("urn:kungfood:problem:no-such-cookbook");
        await Assert
            .That(
                ValueOf<CookbookDetail>(
                    await cookbooks.Get(Household, cookbook.Id, CancellationToken.None)
                ).Recipes.Count
            )
            .IsEqualTo(1);
    }

    [Test]
    public async Task Removing_a_recipe_is_a_204_whether_or_not_it_was_there_and_keeps_the_recipe()
    {
        using var site = Site();
        var cookbooks = Cookbooks(site);
        var cookbook = await MakeCookbook(cookbooks, """{"name":"Weeknights"}""");
        var pie = await MakeRecipe(site, "Pie");
        await cookbooks.AddRecipe(Household, cookbook.Id, pie, CancellationToken.None);

        var first = await cookbooks.RemoveRecipe(
            Household,
            cookbook.Id,
            pie,
            CancellationToken.None
        );
        var second = await cookbooks.RemoveRecipe(
            Household,
            cookbook.Id,
            pie,
            CancellationToken.None
        );
        var noCookbook = await cookbooks.RemoveRecipe(
            Household,
            Guid.NewGuid(),
            pie,
            CancellationToken.None
        );

        await Assert.That(first).IsTypeOf<NoContentResult>();
        await Assert.That(second).IsTypeOf<NoContentResult>();
        await Assert.That(StatusOf(noCookbook)).IsEqualTo(StatusCodes.Status404NotFound);
        await Assert
            .That(
                await site
                    .Services.GetRequiredService<IRecipeRepository>()
                    .ExistsAsync(Household, pie)
            )
            .IsTrue();
    }

    [Test]
    public async Task Setting_the_order_is_a_204_and_an_order_that_is_not_the_cookbook_s_recipes_is_a_409_that_changes_nothing()
    {
        using var site = Site();
        var cookbooks = Cookbooks(site);
        var cookbook = await MakeCookbook(cookbooks, """{"name":"Weeknights"}""");
        var a = await MakeRecipe(site, "A");
        var b = await MakeRecipe(site, "B");
        await cookbooks.AddRecipe(Household, cookbook.Id, a, CancellationToken.None);
        await cookbooks.AddRecipe(Household, cookbook.Id, b, CancellationToken.None);

        var ordered = await cookbooks.SetOrder(
            Household,
            cookbook.Id,
            Body<CookbookOrder>($$"""{"recipeIds":["{{b}}","{{a}}"]}"""),
            CancellationToken.None
        );
        var mismatch = await cookbooks.SetOrder(
            Household,
            cookbook.Id,
            Body<CookbookOrder>($$"""{"recipeIds":["{{b}}"]}"""),
            CancellationToken.None
        );
        var omitted = await cookbooks.SetOrder(
            Household,
            cookbook.Id,
            Body<CookbookOrder>("{}"),
            CancellationToken.None
        );

        await Assert.That(ordered).IsTypeOf<NoContentResult>();
        foreach (var refused in new[] { mismatch, omitted })
        {
            await Assert.That(StatusOf(refused)).IsEqualTo(StatusCodes.Status409Conflict);
            await Assert
                .That(ProblemOf(refused).Type)
                .IsEqualTo("urn:kungfood:problem:cookbook-order-mismatch");
        }
        var read = ValueOf<CookbookDetail>(
            await cookbooks.Get(Household, cookbook.Id, CancellationToken.None)
        );
        await Assert.That(read.Recipes.Select(r => r.Id)).IsEquivalentTo([b, a]);
    }

    [Test]
    public async Task A_cookbook_holding_five_hundred_recipes_refuses_another_with_a_409()
    {
        using var site = Site();
        var cookbooks = Cookbooks(site);
        var cookbook = await MakeCookbook(cookbooks, """{"name":"Everything"}""");
        var repository = site.Services.GetRequiredService<IRecipeRepository>();
        var cookbookRepository = site.Services.GetRequiredService<ICookbookRepository>();
        for (var i = 0; i < 500; i++)
        {
            var recipe = new Recipe(
                Guid.NewGuid(),
                $"R{i}",
                [],
                [],
                DateTimeOffset.UnixEpoch,
                DateTimeOffset.UnixEpoch,
                1
            );
            await repository.AddAsync(Household, recipe, Account);
            await cookbookRepository.AddRecipeAsync(
                Household,
                cookbook.Id,
                recipe.Id,
                DateTimeOffset.UnixEpoch
            );
        }
        var one = await MakeRecipe(site, "One too many");

        var refused = await cookbooks.AddRecipe(
            Household,
            cookbook.Id,
            one,
            CancellationToken.None
        );

        await Assert.That(StatusOf(refused)).IsEqualTo(StatusCodes.Status409Conflict);
        await Assert.That(ProblemOf(refused).Type).IsEqualTo("urn:kungfood:problem:cookbook-full");
    }

    [Test]
    public async Task Deleting_a_cookbook_is_a_204_keeps_its_recipes_and_a_second_delete_is_a_404()
    {
        using var site = Site();
        var cookbooks = Cookbooks(site);
        var cookbook = await MakeCookbook(cookbooks, """{"name":"Weeknights"}""");
        var pie = await MakeRecipe(site, "Pie");
        await cookbooks.AddRecipe(Household, cookbook.Id, pie, CancellationToken.None);

        var deleted = await cookbooks.Delete(Household, cookbook.Id, CancellationToken.None);
        var again = await cookbooks.Delete(Household, cookbook.Id, CancellationToken.None);

        await Assert.That(deleted).IsTypeOf<NoContentResult>();
        await Assert.That(StatusOf(again)).IsEqualTo(StatusCodes.Status404NotFound);
        await Assert.That(ProblemOf(again).Type).IsEqualTo("urn:kungfood:problem:no-such-cookbook");
        await Assert
            .That(
                await site
                    .Services.GetRequiredService<IRecipeRepository>()
                    .ExistsAsync(Household, pie)
            )
            .IsTrue();
    }

    [Test]
    public async Task The_cookbooks_of_a_recipe_are_listed_by_name_and_a_deleted_recipe_leaves_every_cookbook()
    {
        using var site = Site();
        var cookbooks = Cookbooks(site);
        var weeknights = await MakeCookbook(cookbooks, """{"name":"Weeknights"}""");
        var holidays = await MakeCookbook(cookbooks, """{"name":"Holidays"}""");
        var pie = await MakeRecipe(site, "Pie");
        await cookbooks.AddRecipe(Household, weeknights.Id, pie, CancellationToken.None);
        await cookbooks.AddRecipe(Household, holidays.Id, pie, CancellationToken.None);

        var of = ValueOf<IReadOnlyList<RecipeCookbookItem>>(
            await cookbooks.ListOfRecipe(Household, pie, CancellationToken.None)
        );
        await Recipes(site).Delete(Household, pie, CancellationToken.None);
        var after = ValueOf<CookbookDetail>(
            await cookbooks.Get(Household, holidays.Id, CancellationToken.None)
        );
        var gone = await cookbooks.ListOfRecipe(Household, pie, CancellationToken.None);

        await Assert
            .That(JsonSerializer.Serialize(of, Json))
            .IsEqualTo(
                $$"""[{"id":"{{holidays.Id}}","name":"Holidays"},{"id":"{{weeknights.Id}}","name":"Weeknights"}]"""
            );
        await Assert.That(after.Recipes).IsEmpty();
        await Assert.That(StatusOf(gone)).IsEqualTo(StatusCodes.Status404NotFound);
    }

    [Test]
    public async Task Another_household_sees_no_cookbooks_and_gets_a_404_for_every_one_of_this_household_s()
    {
        using var site = Site();
        var cookbook = await MakeCookbook(Cookbooks(site), """{"name":"Weeknights"}""");
        var pie = await MakeRecipe(site, "Pie");
        var theirs = Cookbooks(site, Elsewhere);

        var listed = ValueOf<IReadOnlyList<CookbookListItem>>(
            await theirs.List(Elsewhere, CancellationToken.None)
        );
        var refusals = new[]
        {
            StatusOf(await theirs.Get(Elsewhere, cookbook.Id, CancellationToken.None)),
            StatusOf(
                await theirs.Update(
                    Elsewhere,
                    cookbook.Id,
                    Body<CookbookChanges>("""{"name":"x"}"""),
                    CancellationToken.None
                )
            ),
            StatusOf(await theirs.Delete(Elsewhere, cookbook.Id, CancellationToken.None)),
            StatusOf(await theirs.AddRecipe(Elsewhere, cookbook.Id, pie, CancellationToken.None)),
            StatusOf(
                await theirs.RemoveRecipe(Elsewhere, cookbook.Id, pie, CancellationToken.None)
            ),
            StatusOf(
                await theirs.SetOrder(
                    Elsewhere,
                    cookbook.Id,
                    Body<CookbookOrder>("""{"recipeIds":[]}"""),
                    CancellationToken.None
                )
            ),
            StatusOf(await theirs.ListOfRecipe(Elsewhere, pie, CancellationToken.None)),
        };

        await Assert.That(listed).IsEmpty();
        await Assert
            .That(refusals)
            .IsEquivalentTo(Enumerable.Repeat(StatusCodes.Status404NotFound, 7));
        await Assert
            .That(
                ValueOf<IReadOnlyList<CookbookListItem>>(
                    await Cookbooks(site).List(Household, CancellationToken.None)
                ).Count
            )
            .IsEqualTo(1);
    }

    [Test]
    [Arguments("GET", "cookbooks")]
    [Arguments("POST", "cookbooks")]
    [Arguments("GET", "cookbooks/{c}")]
    [Arguments("PUT", "cookbooks/{c}")]
    [Arguments("DELETE", "cookbooks/{c}")]
    [Arguments("PUT", "cookbooks/{c}/recipes/{r}")]
    [Arguments("DELETE", "cookbooks/{c}/recipes/{r}")]
    [Arguments("PUT", "cookbooks/{c}/order")]
    [Arguments("GET", "recipes/{r}/cookbooks")]
    public async Task Every_cookbook_endpoint_refuses_a_signed_out_request(
        string method,
        string path
    )
    {
        using var site = new BuiltSite();
        using var client = site.CreateClient();
        var request = new HttpRequestMessage(
            new HttpMethod(method),
            $"/api/households/{Guid.NewGuid()}/{path.Replace("{c}", Guid.NewGuid().ToString()).Replace("{r}", Guid.NewGuid().ToString())}"
        );
        request.Headers.Add("X-KF-Request", "1");

        var response = await client.SendAsync(request);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }

    private static async Task<CookbookListItem> MakeCookbook(
        LiveCookbooksController cookbooks,
        string body
    ) =>
        ValueOf<CookbookListItem>(
            await cookbooks.Create(Household, Body<NewCookbook>(body), CancellationToken.None)
        );

    private static async Task<Guid> MakeRecipe(
        WebApplicationFactory<Program> site,
        string title,
        params string[] tags
    )
    {
        var created = await Recipes(site)
            .Create(
                Household,
                Body<NewRecipe>(JsonSerializer.Serialize(new { title, tags }, Json)),
                CancellationToken.None
            );
        return ValueOf<RecipeDetail>(created).Id;
    }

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
                services.RemoveAll<ICookbookRepository>();
                services.AddSingleton<ICookbookRepository, InMemoryCookbookRepository>();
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

    private static LiveCookbooksController Cookbooks(
        WebApplicationFactory<Program> site,
        Guid? household = null
    )
    {
        var http = HttpOf(site, household ?? Household);
        return new LiveCookbooksController(http.RequestServices.GetRequiredService<IMessageBus>())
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

    private static ProblemDetails ProblemOf(ActionResult result) =>
        (ProblemDetails)((ObjectResult)result).Value!;

    private static ProblemDetails ProblemOf<T>(ActionResult<T> result) =>
        (ProblemDetails)((ObjectResult)result.Result!).Value!;

    private static T ValueOf<T>(ActionResult<T> result) =>
        ((ObjectResult)result.Result!).Value is ProblemDetails problem
            ? throw new InvalidOperationException($"{problem.Status}: {problem.Detail}")
            : (T)((ObjectResult)result.Result!).Value!;

    private static int StatusOf(ActionResult result) =>
        ((ObjectResult)result).StatusCode ?? StatusCodes.Status200OK;

    private static int StatusOf<T>(ActionResult<T> result) =>
        ((ObjectResult)result.Result!).StatusCode ?? StatusCodes.Status200OK;
}
