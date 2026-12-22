using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentResults;
using KungFood.Application.Eaters;
using KungFood.Application.Foods;
using KungFood.Application.Recipes;
using KungFood.Domain.Eaters;
using KungFood.Domain.Foods;
using KungFood.Domain.Recipes;

namespace KungFood.Web.Tests;

/// <summary>
/// The endpoints of foods an eater does not eat and nothing behind them: each answer a handler can give is stubbed at the bus
/// (EdgeOnlySite). What the list does is tested in KungFood.Specs/Eaters and on Postgres in KungFood.Integration.Tests (Recipes, Planning).
/// </summary>
public class FoodsAnEaterDoesNotEatOverTheApi
{
    private static readonly Guid Household = Guid.NewGuid();
    private static readonly Guid Sam = Guid.NewGuid();
    private static readonly Guid Robin = Guid.NewGuid();
    private static readonly Guid RecipeId = Guid.NewGuid();
    private static readonly string Eaters = $"/api/households/{Household}/eaters";
    private static readonly string Foods = $"/api/households/{Household}/foods";

    private static Eater CreateRobinExcluding(params EaterFoodExclusion[] foods) =>
        new(Robin, "Robin", null, []) { FoodExclusions = foods };

    private static EaterFoodExclusion CreatePeanutExclusion(FoodExclusionKind kind) =>
        new("peanut", kind) { FoodName = "Peanut" };

    private static StringContent BuildJsonContent(string body) =>
        new(body, MediaTypeHeaderValue.Parse("application/json"));

    private static HttpRequestMessage BuildPutRequest(string body) =>
        new(HttpMethod.Put, $"{Eaters}/{Robin}/foods") { Content = BuildJsonContent(body) };

    [Test]
    public async Task Setting_the_foods_sends_them_with_their_kinds_and_answers_the_eater_as_the_handler_gave_it()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<SetEaterFoods>()
            .RespondWith(
                Result.Ok(
                    CreateRobinExcluding(
                        CreatePeanutExclusion(FoodExclusionKind.Allergy),
                        new EaterFoodExclusion("green-onion", FoodExclusionKind.Avoids)
                        {
                            FoodName = "Green onion",
                        }
                    )
                )
            );

        var response = await site.CreateClient(Sam)
            .SendAsync(
                BuildPutRequest(
                    """{"foods":[{"food":"green-onion","kind":"Avoids"},{"food":"peanut","kind":"Allergy"}]}"""
                )
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(await response.Content.ReadAsStringAsync())
            .IsEqualTo(
                $$"""{"id":"{{Robin}}","name":"Robin","hasLogin":false,"dietaryFlags":[],"foods":[{"food":"peanut","name":"Peanut","kind":"Allergy"},{"food":"green-onion","name":"Green onion","kind":"Avoids"}]}"""
            );
        var sent = site
            .Bus.Invoked.OfType<Wolverine.Envelope>()
            .Select(e => e.Message)
            .OfType<SetEaterFoods>()
            .Single();
        await Assert.That(sent.Caller.HouseholdId).IsEqualTo(Household);
        await Assert.That(sent.Caller.AccountId).IsEqualTo(Sam);
        await Assert.That(sent.EaterId).IsEqualTo(Robin);
        await Assert
            .That(sent.Foods.Select(f => (f.FoodId, f.Kind)))
            .IsEquivalentTo(
                [("green-onion", FoodExclusionKind.Avoids), ("peanut", FoodExclusionKind.Allergy)],
                TUnit.Assertions.Enums.CollectionOrdering.Matching
            );
    }

    [Test]
    [Arguments("""{"foods":[]}""")]
    [Arguments("{}")]
    public async Task An_empty_or_missing_list_is_sent_as_no_foods(string body)
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<SetEaterFoods>()
            .RespondWith(Result.Ok(CreateRobinExcluding()));

        var response = await site.CreateClient(Sam).SendAsync(BuildPutRequest(body));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var sent = site
            .Bus.Invoked.OfType<Wolverine.Envelope>()
            .Select(e => e.Message)
            .OfType<SetEaterFoods>()
            .Single();
        await Assert.That(sent.Foods).IsEmpty();
        await Assert
            .That(
                (await response.Content.ReadFromJsonAsync<JsonElement>())
                    .GetProperty("foods")
                    .GetRawText()
            )
            .IsEqualTo("[]");
    }

    [Test]
    public async Task A_read_of_the_eater_and_the_list_of_eaters_carry_the_foods()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<GetEater>(q => q.EaterId == Robin)
            .RespondWith(
                Result.Ok(CreateRobinExcluding(CreatePeanutExclusion(FoodExclusionKind.Allergy)))
            );
        site.Bus.WhenInvokedMessageOf<ListEaters>()
            .RespondWith(
                Result.Ok<IReadOnlyList<Eater>>([
                    CreateRobinExcluding(CreatePeanutExclusion(FoodExclusionKind.Avoids)),
                    new Eater(Sam, "Sam", Sam, []),
                ])
            );

        var read = await site.CreateClient(Sam).GetFromJsonAsync<JsonElement>($"{Eaters}/{Robin}");
        var listed = await site.CreateClient(Sam).GetFromJsonAsync<JsonElement>(Eaters);

        await Assert
            .That(read.GetProperty("foods").GetRawText())
            .IsEqualTo("""[{"food":"peanut","name":"Peanut","kind":"Allergy"}]""");
        await Assert
            .That(listed[0].GetProperty("foods").GetRawText())
            .IsEqualTo("""[{"food":"peanut","name":"Peanut","kind":"Avoids"}]""");
        await Assert.That(listed[1].GetProperty("foods").GetRawText()).IsEqualTo("[]");
    }

    [Test]
    [Arguments(EaterFoodsProblem.UnknownFood, "not-a-food", "unknown-food")]
    [Arguments(EaterFoodsProblem.FoodRepeated, "peanut", "food-repeated")]
    [Arguments(EaterFoodsProblem.TooMany, null, "too-many")]
    public async Task A_list_the_app_refuses_is_a_400_with_the_reason_and_the_food(
        EaterFoodsProblem problem,
        string? food,
        string reason
    )
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<SetEaterFoods>()
            .RespondWith(
                Result.Fail<Eater>(new EaterFoodsInvalid(new EaterFoodsFault(problem, food)))
            );

        var response = await site.CreateClient(Sam).SendAsync(BuildPutRequest("""{"foods":[]}"""));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert
            .That(response.Content.Headers.ContentType?.MediaType)
            .IsEqualTo("application/problem+json");
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(body.GetProperty("type").GetString())
            .IsEqualTo("urn:kungfood:problem:eater-foods-invalid");
        await Assert.That(body.GetProperty("reason").GetString()).IsEqualTo(reason);
        await Assert
            .That(body.TryGetProperty("food", out var named) ? named.GetString() : null)
            .IsEqualTo(food);
    }

    [Test]
    public async Task An_eater_who_is_not_in_the_household_is_a_404()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<SetEaterFoods>()
            .RespondWith(Result.Fail<Eater>(new NoSuchEater()));

        var response = await site.CreateClient(Sam).SendAsync(BuildPutRequest("""{"foods":[]}"""));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert
            .That(
                (await response.Content.ReadFromJsonAsync<JsonElement>())
                    .GetProperty("type")
                    .GetString()
            )
            .IsEqualTo("urn:kungfood:problem:no-such-eater");
    }

    [Test]
    [Arguments("""{"foods":[{"food":"peanut","kind":"Dislikes"}]}""")]
    [Arguments("""{"foods":[{"food":"peanut"}]}""")]
    public async Task A_missing_or_unknown_kind_cannot_be_read_as_a_request_and_sends_nothing(
        string body
    )
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);

        var response = await site.CreateClient(Sam).SendAsync(BuildPutRequest(body));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert
            .That(
                site.Bus.Invoked.OfType<Wolverine.Envelope>()
                    .Select(e => e.Message)
                    .OfType<SetEaterFoods>()
            )
            .IsEmpty();
    }

    [Test]
    public async Task A_search_asks_for_the_text_as_given_and_answers_each_food_with_its_category_aisle_and_matched_name()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<SearchFoods>(q => q.Text == "scallion")
            .RespondWith(
                Result.Ok<IReadOnlyList<FoodMatch>>([
                    new(
                        new Food(
                            "green-onion",
                            "Green onion",
                            ["scallion"],
                            FoodCategory.Vegetable,
                            FoodAisle.Produce
                        ),
                        "scallion",
                        true
                    ),
                    new(
                        new Food("onion", "Onion", [], FoodCategory.Vegetable, FoodAisle.Produce),
                        null,
                        false
                    ),
                ])
            );
        site.Bus.WhenInvokedMessageOf<SearchFoods>(q => q.Text is "" or " ")
            .RespondWith(Result.Ok<IReadOnlyList<FoodMatch>>([]));

        var found = await site.CreateClient(Sam).GetAsync($"{Foods}?q=scallion");
        var blank = await site.CreateClient(Sam).GetAsync($"{Foods}?q=%20");
        var absent = await site.CreateClient(Sam).GetAsync(Foods);

        await Assert.That(found.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(await found.Content.ReadAsStringAsync())
            .IsEqualTo(
                """[{"id":"green-onion","name":"Green onion","category":"Vegetable","aisle":"Produce","exact":true,"matchedName":"scallion"},{"id":"onion","name":"Onion","category":"Vegetable","aisle":"Produce","exact":false}]"""
            );
        await Assert.That(await blank.Content.ReadAsStringAsync()).IsEqualTo("[]");
        await Assert.That(await absent.Content.ReadAsStringAsync()).IsEqualTo("[]");
        await Assert
            .That(
                site.Bus.Invoked.OfType<Wolverine.Envelope>()
                    .Select(e => e.Message)
                    .OfType<SearchFoods>()
                    .Select(q => q.Text)
            )
            .IsEquivalentTo(["scallion", "", ""]);
    }

    [Test]
    public async Task A_recipe_read_names_the_conflicts_and_the_ones_it_has_none_of_leave_them_off_the_wire()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var line = Guid.NewGuid();
        var plain = Guid.NewGuid();
        var satay = new Recipe(
            RecipeId,
            "Satay",
            [],
            [],
            McpRecipeFixtures.Day,
            McpRecipeFixtures.Day,
            1
        )
        {
            FoodConflicts =
            [
                new RecipeFoodConflict(
                    Robin,
                    "Robin",
                    "peanut",
                    "Peanut",
                    FoodExclusionKind.Allergy,
                    [line]
                ),
            ],
        };
        site.Bus.WhenInvokedMessageOf<GetRecipe>(q => q.RecipeId == RecipeId)
            .RespondWith(Result.Ok(satay));
        site.Bus.WhenInvokedMessageOf<GetRecipe>(q => q.RecipeId == plain)
            .RespondWith(
                Result.Ok(
                    new Recipe(
                        plain,
                        "Toast",
                        [],
                        [],
                        McpRecipeFixtures.Day,
                        McpRecipeFixtures.Day,
                        1
                    )
                )
            );

        var read = await site.CreateClient(Sam)
            .GetFromJsonAsync<JsonElement>($"/api/households/{Household}/recipes/{RecipeId}");
        var without = await site.CreateClient(Sam)
            .GetAsync($"/api/households/{Household}/recipes/{plain}");

        await Assert
            .That(read.GetProperty("foodConflicts").GetRawText())
            .IsEqualTo(
                $$"""[{"eaterId":"{{Robin}}","eaterName":"Robin","food":"peanut","foodName":"Peanut","kind":"Allergy","lineIds":["{{line}}"]}]"""
            );
        var written = await without.Content.ReadAsStringAsync();
        await Assert.That(written).DoesNotContain("foodConflicts");
    }
}
