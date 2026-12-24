using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Application.Shopping;
using KungFood.Domain.Foods;
using KungFood.Domain.Shopping;
using KungFood.Kitchen;

namespace KungFood.Web.Tests;

/// <summary>
/// The shopping list endpoints and nothing behind them: each answer a handler can give is stubbed at the bus (EdgeOnlySite). What the list
/// does is tested on Postgres, in KungFood.Integration.Tests/Shopping.
/// </summary>
public class ShoppingOverTheApi
{
    private static readonly Guid Household = Guid.NewGuid();
    private static readonly Guid Sam = Guid.NewGuid();
    private static readonly Guid Stranger = Guid.NewGuid();
    private static readonly Guid RecipeId = Guid.NewGuid();
    private static readonly Guid ItemId = Guid.NewGuid();
    private static readonly Guid LineId = Guid.NewGuid();
    private static readonly DateTimeOffset Day = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);
    private static readonly string Root = $"/api/households/{Household}/shopping-list";

    private static readonly ShoppingContribution Bread = new(
        Guid.NewGuid(),
        Guid.NewGuid(),
        "Bread",
        "200 g flour",
        Quantity.Exact(new Rational(200), Unit.Gram),
        Rational.One
    );

    private static readonly ShoppingContribution Pancakes = new(
        Guid.NewGuid(),
        RecipeId,
        "Pancakes",
        "1/3 cup flour",
        Quantity.Exact(new Rational(1, 2), Unit.Cup),
        new Rational(3, 2)
    );

    private static readonly ShoppingListView Listed = new(
        [
            new ShoppingAisle(
                FoodAisle.BakingAndSweeteners,
                [
                    new ShoppingItemView(
                        new ShoppingItem(ItemId, "flour", "Flour", false, Day, [Bread, Pancakes]),
                        new ShoppingAmount([Quantity.Exact(new Rational(325), Unit.Gram)], true)
                    ),
                ]
            ),
            new ShoppingAisle(
                null,
                [
                    new ShoppingItemView(
                        new ShoppingItem(
                            Guid.NewGuid(),
                            null,
                            "unicorn glitter",
                            true,
                            Day,
                            [Bread with { RecipeId = null, RecipeTitle = null, Quantity = null }]
                        ),
                        new ShoppingAmount([], false)
                    ),
                ]
            ),
        ],
        4
    );

    [Test]
    public async Task The_list_is_a_200_of_aisles_items_amounts_and_the_contributions_that_made_them()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<GetShoppingList>(q => q.Caller.HouseholdId == Household)
            .RespondWith(Result.Ok(Listed));

        var response = await site.CreateClient(Sam).GetAsync(Root);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var list = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(list.GetProperty("version").GetInt64()).IsEqualTo(4);
        var aisles = list.GetProperty("aisles");
        await Assert
            .That(aisles[0].GetProperty("aisle").GetString())
            .IsEqualTo("BakingAndSweeteners");
        await Assert.That(aisles[1].TryGetProperty("aisle", out _)).IsFalse();
        var flour = aisles[0].GetProperty("items")[0];
        await Assert
            .That(flour.EnumerateObject().Select(p => p.Name))
            .IsEquivalentTo(["id", "text", "checked", "amount", "contributions", "foodId"]);
        await Assert.That(flour.GetProperty("id").GetGuid()).IsEqualTo(ItemId);
        await Assert.That(flour.GetProperty("text").GetString()).IsEqualTo("Flour");
        await Assert.That(flour.GetProperty("checked").GetBoolean()).IsFalse();
        await Assert.That(flour.GetProperty("foodId").GetString()).IsEqualTo("flour");
        await Assert
            .That(flour.GetProperty("amount").GetRawText())
            .IsEqualTo(
                """{"parts":[{"quantity":{"numerator":325,"denominator":1},"unit":"g"}],"estimate":true,"source":"usda"}"""
            );
        var contribution = flour.GetProperty("contributions")[1];
        await Assert.That(contribution.GetProperty("id").GetGuid()).IsEqualTo(Pancakes.Id);
        await Assert.That(contribution.GetProperty("recipeId").GetGuid()).IsEqualTo(RecipeId);
        await Assert
            .That(contribution.GetProperty("recipeTitle").GetString())
            .IsEqualTo("Pancakes");
        await Assert
            .That(contribution.GetProperty("lineText").GetString())
            .IsEqualTo("1/3 cup flour");
        await Assert
            .That(contribution.GetProperty("scale").GetRawText())
            .IsEqualTo("""{"numerator":3,"denominator":2}""");
        await Assert
            .That(contribution.GetProperty("quantity").GetRawText())
            .IsEqualTo("""{"numerator":1,"denominator":2}""");
        await Assert.That(contribution.GetProperty("unit").GetString()).IsEqualTo("cup");
        var plain = aisles[1].GetProperty("items")[0];
        await Assert.That(plain.TryGetProperty("foodId", out _)).IsFalse();
        await Assert.That(plain.GetProperty("checked").GetBoolean()).IsTrue();
        await Assert
            .That(plain.GetProperty("contributions")[0].TryGetProperty("recipeId", out _))
            .IsFalse();
    }

    [Test]
    public async Task A_list_nobody_used_reads_as_an_empty_200()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<GetShoppingList>()
            .RespondWith(Result.Ok(new ShoppingListView([], 0)));

        var response = await site.CreateClient(Sam).GetAsync(Root);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(await response.Content.ReadAsStringAsync())
            .IsEqualTo("""{"aisles":[],"version":0}""");
    }

    [Test]
    public async Task Putting_a_recipe_on_the_list_sends_its_scale_and_the_lines_left_out_on_and_is_a_200_of_the_list()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<AddRecipeToShoppingList>(c =>
                c.Caller.HouseholdId == Household
                && c.RecipeId == RecipeId
                && c.ScaleNumerator == 3
                && c.ScaleDenominator == 2
                && c.LeftOut.SequenceEqual(new[] { LineId })
            )
            .RespondWith(Result.Ok(Listed));

        var response = await site.CreateClient(Sam)
            .PutAsJsonAsync(
                $"{Root}/recipes/{RecipeId}",
                new { scale = new { numerator = 3, denominator = 2 }, leftOut = new[] { LineId } }
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var list = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(list.GetProperty("version").GetInt64()).IsEqualTo(4);
    }

    [Test]
    public async Task A_body_without_a_scale_or_lines_is_sent_on_as_neither_for_the_rules_to_default()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<AddRecipeToShoppingList>(c =>
                c.ScaleNumerator is null && c.ScaleDenominator is null && c.LeftOut.Count == 0
            )
            .RespondWith(Result.Ok(Listed));

        var response = await site.CreateClient(Sam)
            .PutAsJsonAsync($"{Root}/recipes/{RecipeId}", new { });

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    public async Task An_item_typed_by_hand_sends_its_text_and_id_on_and_is_a_200_of_the_list()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<AddShoppingItem>(c =>
                c.Caller.HouseholdId == Household
                && c.Text == "oat milk"
                && c.ItemId == ItemId.ToString()
            )
            .RespondWith(Result.Ok(Listed));

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync($"{Root}/items", new { text = "oat milk", id = ItemId.ToString() });

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(
                (await response.Content.ReadFromJsonAsync<JsonElement>())
                    .GetProperty("aisles")
                    .GetArrayLength()
            )
            .IsEqualTo(2);
    }

    [Test]
    public async Task A_body_without_text_is_sent_on_as_no_text_for_the_rules_to_refuse()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<AddShoppingItem>(c => c.Text is null && c.ItemId is null)
            .RespondWith(
                Result.Fail<ShoppingListView>(
                    new ShoppingTextInvalid(
                        ShoppingTextProblem.Missing,
                        ShoppingListRules.TextMaxLength
                    )
                )
            );

        var response = await site.CreateClient(Sam).PostAsJsonAsync($"{Root}/items", new { });

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task Checking_or_unchecking_an_item_sends_the_flag_on_and_is_a_200_of_the_list(
        bool isChecked
    )
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<SetShoppingItemChecked>(c =>
                c.Caller.HouseholdId == Household && c.ItemId == ItemId && c.Checked == isChecked
            )
            .RespondWith(Result.Ok(Listed));

        var response = await site.CreateClient(Sam)
            .PutAsJsonAsync($"{Root}/items/{ItemId}/checked", new { @checked = isChecked });

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    public async Task Changing_an_amount_sends_its_parts_on_and_is_a_200_with_what_is_needed()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var changed = new ShoppingItemView(
            new ShoppingItem(ItemId, "flour", "Flour", false, Day, [Bread]),
            new ShoppingAmount([Quantity.Exact(new Rational(1), Unit.Pound)], false),
            new ShoppingAmount([Quantity.Exact(new Rational(200), Unit.Gram)], false)
        );
        site.Bus.WhenInvokedMessageOf<ChangeShoppingItemAmount>(c =>
                c.Caller.HouseholdId == Household
                && c
                    is {
                        Numerator: 1,
                        Denominator: 2,
                        ToNumerator: 3,
                        ToDenominator: 4,
                        Unit: "lb",
                    }
                && c.ItemId == ItemId
            )
            .RespondWith(Result.Ok(new ShoppingListView([new ShoppingAisle(null, [changed])], 5)));

        var response = await site.CreateClient(Sam)
            .PutAsJsonAsync(
                $"{Root}/items/{ItemId}/amount",
                new
                {
                    quantity = new { numerator = 1, denominator = 2 },
                    quantityTo = new { numerator = 3, denominator = 4 },
                    unit = "lb",
                }
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var item = (await response.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("aisles")[0]
            .GetProperty("items")[0];
        await Assert
            .That(item.GetProperty("needed").GetRawText())
            .IsEqualTo(
                """{"parts":[{"quantity":{"numerator":200,"denominator":1},"unit":"g"}],"estimate":false}"""
            );
    }

    [Test]
    [Arguments("RemoveRecipe")]
    [Arguments("DeleteItem")]
    [Arguments("ClearChecked")]
    public async Task A_change_with_no_body_is_a_200_of_the_list_as_it_is_now(string endpoint)
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        Answer(site, endpoint, null);

        var response = await site.CreateClient(Sam).SendAsync(BuildRequest(endpoint));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var list = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(list.GetProperty("version").GetInt64()).IsEqualTo(4);
    }

    [Test]
    [Arguments("AddRecipe", "shopping-scale-invalid", 400, null)]
    [Arguments("AddRecipe", "no-such-recipe", 404, null)]
    [Arguments("RemoveRecipe", "recipe-not-on-shopping-list", 404, null)]
    [Arguments("AddItem", "shopping-text-invalid", 400, "missing")]
    [Arguments("AddItem", "shopping-text-invalid", 400, "too-long")]
    [Arguments("AddItem", "shopping-item-id-invalid", 400, null)]
    [Arguments("SetChecked", "no-such-shopping-item", 404, null)]
    [Arguments("DeleteItem", "no-such-shopping-item", 404, null)]
    [Arguments("ChangeAmount", "shopping-amount-invalid", 400, null)]
    [Arguments("ChangeAmount", "no-such-shopping-item", 404, null)]
    public async Task Each_refusal_is_its_problem_with_its_status(
        string endpoint,
        string slug,
        int status,
        string? reason
    )
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        Answer(site, endpoint, CreateRefusal(slug, reason));

        var response = await site.CreateClient(Sam).SendAsync(BuildRequest(endpoint));

        await Assert.That((int)response.StatusCode).IsEqualTo(status);
        await Assert
            .That(response.Content.Headers.ContentType?.MediaType)
            .IsEqualTo("application/problem+json");
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(problem.GetProperty("type").GetString())
            .IsEqualTo($"urn:kungfood:problem:{slug}");
        await Assert.That(problem.GetProperty("status").GetInt32()).IsEqualTo(status);
        await Assert
            .That(problem.TryGetProperty("reason", out var given) ? given.GetString() : null)
            .IsEqualTo(reason);
    }

    [Test]
    [MethodDataSource(nameof(ListEndpoints))]
    public async Task Every_shopping_list_endpoint_refuses_a_signed_out_request(string endpoint)
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);

        var response = await site.CreateClient().SendAsync(BuildRequest(endpoint));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(site.Bus.Invoked).IsEmpty();
    }

    [Test]
    [MethodDataSource(nameof(ListEndpoints))]
    public async Task Every_shopping_list_endpoint_answers_an_account_that_is_not_a_member_as_no_such_household_and_asks_nothing_of_the_list(
        string endpoint
    )
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);

        var response = await site.CreateClient(Stranger).SendAsync(BuildRequest(endpoint));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(problem.GetProperty("type").GetString())
            .IsEqualTo("urn:kungfood:problem:no-such-household");
        await Assert.That(site.Bus.Invoked.Count).IsEqualTo(1);
    }

    public static IEnumerable<string> ListEndpoints() =>
        [
            "Get",
            "AddRecipe",
            "RemoveRecipe",
            "AddItem",
            "SetChecked",
            "ChangeAmount",
            "DeleteItem",
            "ClearChecked",
        ];

    private static HttpRequestMessage BuildRequest(string endpoint)
    {
        var (method, path, body) = endpoint switch
        {
            "Get" => (HttpMethod.Get, Root, null),
            "AddRecipe" => (HttpMethod.Put, $"{Root}/recipes/{RecipeId}", (object?)new { }),
            "RemoveRecipe" => (HttpMethod.Delete, $"{Root}/recipes/{RecipeId}", null),
            "AddItem" => (HttpMethod.Post, $"{Root}/items", new { text = "oat milk" }),
            "SetChecked" => (
                HttpMethod.Put,
                $"{Root}/items/{ItemId}/checked",
                new { @checked = true }
            ),
            "ChangeAmount" => (HttpMethod.Put, $"{Root}/items/{ItemId}/amount", new { }),
            "DeleteItem" => (HttpMethod.Delete, $"{Root}/items/{ItemId}", null),
            "ClearChecked" => (HttpMethod.Delete, $"{Root}/checked", null),
            _ => throw new ArgumentOutOfRangeException(nameof(endpoint)),
        };
        return new HttpRequestMessage(method, path)
        {
            Content = body is null ? null : JsonContent.Create(body),
        };
    }

    /// <summary>The answer the endpoint's message gets: the refusal, or the list when there is none.</summary>
    private static void Answer(EdgeOnlySite site, string endpoint, IError? refusal)
    {
        var answer = refusal is null ? Result.Ok(Listed) : Result.Fail<ShoppingListView>(refusal);
        switch (endpoint)
        {
            case "AddRecipe":
                site.Bus.WhenInvokedMessageOf<AddRecipeToShoppingList>().RespondWith(answer);
                break;
            case "RemoveRecipe":
                site.Bus.WhenInvokedMessageOf<RemoveRecipeFromShoppingList>(c =>
                        c.RecipeId == RecipeId
                    )
                    .RespondWith(answer);
                break;
            case "AddItem":
                site.Bus.WhenInvokedMessageOf<AddShoppingItem>().RespondWith(answer);
                break;
            case "SetChecked":
                site.Bus.WhenInvokedMessageOf<SetShoppingItemChecked>().RespondWith(answer);
                break;
            case "ChangeAmount":
                site.Bus.WhenInvokedMessageOf<ChangeShoppingItemAmount>().RespondWith(answer);
                break;
            case "DeleteItem":
                site.Bus.WhenInvokedMessageOf<DeleteShoppingItem>(c => c.ItemId == ItemId)
                    .RespondWith(answer);
                break;
            case "ClearChecked":
                site.Bus.WhenInvokedMessageOf<ClearCheckedShoppingItems>().RespondWith(answer);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(endpoint));
        }
    }

    private static IError CreateRefusal(string slug, string? reason) =>
        slug switch
        {
            "shopping-scale-invalid" => new ShoppingScaleInvalid(1_000_000),
            "no-such-recipe" => new NoSuchRecipe(),
            "recipe-not-on-shopping-list" => new RecipeNotOnShoppingList(),
            "shopping-text-invalid" => new ShoppingTextInvalid(
                reason == "missing" ? ShoppingTextProblem.Missing : ShoppingTextProblem.TooLong,
                ShoppingListRules.TextMaxLength
            ),
            "shopping-item-id-invalid" => new ShoppingItemIdInvalid(),
            "no-such-shopping-item" => new NoSuchShoppingItem(),
            "shopping-amount-invalid" => new ShoppingAmountInvalid(),
            _ => throw new ArgumentOutOfRangeException(nameof(slug)),
        };
}
