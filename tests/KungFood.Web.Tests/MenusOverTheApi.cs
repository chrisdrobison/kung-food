using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentResults;
using KungFood.Application.Menus;
using KungFood.Application.Recipes;
using KungFood.Domain.Menus;
using KungFood.Kitchen;

namespace KungFood.Web.Tests;

/// <summary>
/// The menu endpoints and nothing behind them: each answer a handler can give is stubbed at the bus (EdgeOnlySite). What a menu does is
/// tested in KungFood.Specs/Rules/Menus and on Postgres in KungFood.Integration.Tests/Menus.
/// </summary>
public class MenusOverTheApi
{
    private static readonly Guid Household = Guid.NewGuid();
    private static readonly Guid Sam = Guid.NewGuid();
    private static readonly Guid Stranger = Guid.NewGuid();
    private static readonly Guid MenuId = Guid.NewGuid();
    private static readonly Guid DishId = Guid.NewGuid();
    private static readonly Guid RecipeId = Guid.NewGuid();
    private static readonly DateOnly Christmas = new(2026, 12, 25);
    private static readonly string Root = $"/api/households/{Household}/menus";

    private static MenuView CreateView()
    {
        var turkey = new MenuDish(DishId, RecipeId, "Roast turkey", new Rational(3, 2));
        var menu = new Menu(
            MenuId,
            "Christmas dinner",
            Christmas,
            new TimeOnly(17, 0),
            [turkey],
            8
        );
        return MenuRules.BuildView(
            menu,
            new Dictionary<Guid, Domain.Recipes.RecipeListing>
            {
                [RecipeId] = new(
                    RecipeId,
                    "Roast turkey",
                    DateTimeOffset.UnixEpoch,
                    TotalMinutes: 270,
                    CookMinutes: 240,
                    Yield: new Domain.Recipes.RecipeYield(4, null, "servings")
                ),
            }
        );
    }

    [Test]
    public async Task Listing_menus_is_a_200_with_each_menus_people_first_start_and_dishes()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<ListMenus>(q => q.Caller.HouseholdId == Household)
            .RespondWith<IReadOnlyList<MenuView>>([
                CreateView(),
                MenuRules.BuildView(
                    new Menu(MenuId, "Lunch", Christmas, new TimeOnly(12, 0), []),
                    new Dictionary<Guid, Domain.Recipes.RecipeListing>()
                ),
            ]);

        var response = await site.CreateClient(Sam).GetAsync(Root);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That((await response.Content.ReadFromJsonAsync<JsonElement>()).GetRawText())
            .IsEqualTo(
                $$"""[{"id":"{{MenuId}}","name":"Christmas dinner","date":"2026-12-25","serveTime":"17:00","dishes":[{"recipeId":"{{RecipeId}}","title":"Roast turkey","recipeGone":false}],"people":8,"firstStartAt":"2026-12-25T12:30:00"},{"id":"{{MenuId}}","name":"Lunch","date":"2026-12-25","serveTime":"12:00","dishes":[]}]"""
            );
    }

    [Test]
    public async Task Making_a_menu_sends_the_name_day_and_time_and_is_a_201_of_the_menu_with_its_address()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<CreateMenu>(c =>
                c.Caller.HouseholdId == Household
                && c.Name == " Christmas dinner "
                && c.Date == Christmas
                && c.ServeTime == new TimeOnly(17, 0)
                && c.People == 8
            )
            .RespondWith(Result.Ok(CreateView()));

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync(
                Root,
                new
                {
                    name = " Christmas dinner ",
                    date = "2026-12-25",
                    serveTime = "17:00",
                    people = 8,
                }
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(response.Headers.Location!.ToString()).EndsWith($"/menus/{MenuId}");
        var menu = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(menu.GetProperty("id").GetGuid()).IsEqualTo(MenuId);
    }

    [Test]
    [Arguments("5pm")]
    [Arguments("17:00:00")]
    [Arguments("25:00")]
    public async Task A_serving_time_that_is_not_HH_mm_is_a_400_and_asks_nothing(string time)
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync(
                Root,
                new
                {
                    name = "Lunch",
                    date = "2026-12-25",
                    serveTime = time,
                }
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(site.Bus.Invoked.Count).IsEqualTo(1);
    }

    [Test]
    public async Task Reading_a_menu_is_a_200_with_its_dishes_a_timeline_in_local_time_and_the_untimed_ids()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<GetMenu>(q => q.MenuId == MenuId)
            .RespondWith(Result.Ok(CreateView()));

        var response = await site.CreateClient(Sam).GetAsync($"{Root}/{MenuId}");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var menu = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(menu.GetProperty("serveTime").GetString()).IsEqualTo("17:00");
        await Assert.That(menu.GetProperty("people").GetInt32()).IsEqualTo(8);
        var dish = menu.GetProperty("dishes")[0];
        await Assert.That(dish.GetProperty("id").GetGuid()).IsEqualTo(DishId);
        await Assert.That(dish.GetProperty("recipeId").GetGuid()).IsEqualTo(RecipeId);
        await Assert.That(dish.GetProperty("title").GetString()).IsEqualTo("Roast turkey");
        await Assert.That(dish.GetProperty("recipeGone").GetBoolean()).IsFalse();
        await Assert
            .That(dish.GetProperty("scale").GetRawText())
            .IsEqualTo("""{"numerator":3,"denominator":2}""");
        await Assert
            .That(dish.GetProperty("yield").GetRawText())
            .IsEqualTo(
                """{"amount":{"numerator":4,"denominator":1},"amountTo":null,"unit":"servings"}"""
            );
        var timeline = menu.GetProperty("timeline");
        await Assert.That(timeline[0].GetProperty("at").GetString()).StartsWith("2026-12-25T12:30");
        await Assert.That(timeline[0].GetProperty("kind").GetString()).IsEqualTo("Start");
        await Assert.That(timeline[0].GetProperty("dishId").GetGuid()).IsEqualTo(DishId);
        await Assert.That(timeline[1].GetProperty("kind").GetString()).IsEqualTo("StartCooking");
        await Assert.That(timeline[2].GetProperty("kind").GetString()).IsEqualTo("Serve");
        await Assert.That(timeline[2].TryGetProperty("dishId", out _)).IsFalse();
        await Assert.That(menu.GetProperty("untimedDishIds").GetRawText()).IsEqualTo("[]");
    }

    [Test]
    public async Task Changing_a_menu_sends_the_name_day_and_time_and_is_a_200_of_the_menu()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<UpdateMenu>(c =>
                c.MenuId == MenuId
                && c.Name == "Boxing day"
                && c.Date == Christmas.AddDays(1)
                && c.ServeTime == new TimeOnly(9, 30)
                && c.People == 10
            )
            .RespondWith(Result.Ok(CreateView()));

        var response = await site.CreateClient(Sam)
            .PutAsJsonAsync(
                $"{Root}/{MenuId}",
                new
                {
                    name = "Boxing day",
                    date = "2026-12-26",
                    serveTime = "09:30",
                    people = 10,
                }
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    public async Task Deleting_a_menu_is_a_204()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<DeleteMenu>(c => c.MenuId == MenuId).RespondWith(Result.Ok());

        var response = await site.CreateClient(Sam).DeleteAsync($"{Root}/{MenuId}");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task Adding_a_dish_sends_the_recipe_the_scale_parts_and_the_position_and_is_a_200_of_the_menu()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<AddMenuDish>(c =>
                c.MenuId == MenuId
                && c.RecipeId == RecipeId
                && c.ScaleNumerator == 3
                && c.ScaleDenominator == 2
                && c.Position == 1
            )
            .RespondWith(Result.Ok(CreateView()));

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync(
                $"{Root}/{MenuId}/dishes",
                new
                {
                    recipeId = RecipeId,
                    scale = new { numerator = 3, denominator = 2 },
                    position = 1,
                }
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    public async Task Changing_a_dishs_scale_is_a_200_of_the_menu()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<UpdateMenuDish>(c =>
                c.MenuId == MenuId
                && c.DishId == DishId
                && c.ScaleNumerator == 2
                && c.ScaleDenominator == 1
            )
            .RespondWith(Result.Ok(CreateView()));

        var response = await site.CreateClient(Sam)
            .PutAsJsonAsync(
                $"{Root}/{MenuId}/dishes/{DishId}",
                new { scale = new { numerator = 2, denominator = 1 } }
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    public async Task Removing_a_dish_is_a_200_of_the_menu()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<RemoveMenuDish>(c => c.MenuId == MenuId && c.DishId == DishId)
            .RespondWith(Result.Ok(CreateView()));

        var response = await site.CreateClient(Sam).DeleteAsync($"{Root}/{MenuId}/dishes/{DishId}");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    [Arguments("menu-name-invalid", 400)]
    [Arguments("menu-people-invalid", 400)]
    [Arguments("dish-scale-invalid", 400)]
    [Arguments("too-many-menus", 409)]
    [Arguments("menu-full", 409)]
    [Arguments("recipe-already-on-menu", 409)]
    [Arguments("no-such-menu", 404)]
    [Arguments("no-such-dish", 404)]
    [Arguments("no-such-recipe", 404)]
    public async Task A_refusal_is_its_problem_with_its_status(string slug, int status)
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        IError refusal = slug switch
        {
            "menu-name-invalid" => new MenuNameInvalid(80),
            "menu-people-invalid" => new MenuPeopleInvalid(100),
            "dish-scale-invalid" => new DishScaleInvalid(1_000_000),
            "too-many-menus" => new TooManyMenus(100),
            "menu-full" => new MenuFull(30),
            "recipe-already-on-menu" => new RecipeAlreadyOnMenu(),
            "no-such-menu" => new NoSuchMenu(),
            "no-such-dish" => new NoSuchDish(),
            _ => new NoSuchRecipe(),
        };
        site.Bus.WhenInvokedMessageOf<AddMenuDish>().RespondWith(Result.Fail<MenuView>(refusal));

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync($"{Root}/{MenuId}/dishes", new { recipeId = RecipeId });

        await Assert.That((int)response.StatusCode).IsEqualTo(status);
        await Assert
            .That(
                (await response.Content.ReadFromJsonAsync<JsonElement>())
                    .GetProperty("type")
                    .GetString()
            )
            .IsEqualTo($"urn:kungfood:problem:{slug}");
    }

    public static IEnumerable<string> ListEndpoints() =>
        ["List", "Create", "Get", "Change", "Delete", "AddDish", "ChangeDish", "RemoveDish"];

    private static HttpRequestMessage BuildRequest(string endpoint)
    {
        var menu = new
        {
            name = "x",
            date = "2026-12-25",
            serveTime = "17:00",
        };
        var (method, path, body) = endpoint switch
        {
            "List" => (HttpMethod.Get, Root, null),
            "Create" => (HttpMethod.Post, Root, (object?)menu),
            "Get" => (HttpMethod.Get, $"{Root}/{MenuId}", null),
            "Change" => (HttpMethod.Put, $"{Root}/{MenuId}", menu),
            "Delete" => (HttpMethod.Delete, $"{Root}/{MenuId}", null),
            "AddDish" => (HttpMethod.Post, $"{Root}/{MenuId}/dishes", new { recipeId = RecipeId }),
            "ChangeDish" => (HttpMethod.Put, $"{Root}/{MenuId}/dishes/{DishId}", new { }),
            "RemoveDish" => (HttpMethod.Delete, $"{Root}/{MenuId}/dishes/{DishId}", null),
            _ => throw new ArgumentOutOfRangeException(nameof(endpoint)),
        };
        return new HttpRequestMessage(method, path)
        {
            Content = body is null ? null : JsonContent.Create(body),
        };
    }

    [Test]
    [MethodDataSource(nameof(ListEndpoints))]
    public async Task Every_menu_endpoint_refuses_a_request_nobody_signed_in_for(string endpoint)
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);

        var response = await site.CreateClient().SendAsync(BuildRequest(endpoint));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(site.Bus.Invoked).IsEmpty();
    }

    [Test]
    [MethodDataSource(nameof(ListEndpoints))]
    public async Task Every_menu_endpoint_answers_an_account_that_is_not_a_member_as_no_such_household(
        string endpoint
    )
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);

        var response = await site.CreateClient(Stranger).SendAsync(BuildRequest(endpoint));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert
            .That(
                (await response.Content.ReadFromJsonAsync<JsonElement>())
                    .GetProperty("type")
                    .GetString()
            )
            .IsEqualTo("urn:kungfood:problem:no-such-household");
        await Assert.That(site.Bus.Invoked.Count).IsEqualTo(1);
    }
}
