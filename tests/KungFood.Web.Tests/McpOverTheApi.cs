using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using FluentResults;
using KungFood.Application.AccessTokens;
using KungFood.Application.Planning;
using KungFood.Application.Recipes;
using KungFood.Application.Shopping;
using KungFood.Domain.AccessTokens;
using KungFood.Domain.Eaters;
using KungFood.Domain.Foods;
using KungFood.Domain.Households;
using KungFood.Domain.Planning;
using KungFood.Domain.Recipes;
using KungFood.Domain.Shopping;
using KungFood.Kitchen;
using TUnit.Assertions.Enums;

namespace KungFood.Web.Tests;

/// <summary>
/// The read tools of /mcp and nothing behind them: each answer a handler can give is stubbed at the bus (EdgeOnlySite). What the handlers
/// do is tested on Postgres, in KungFood.Integration.Tests (Recipes, Planning, Shopping).
/// </summary>
public class McpOverTheApi
{
    private static readonly string[] ReadTools =
    [
        "get_cookbook",
        "get_pantry",
        "get_planning_context",
        "get_recipe",
        "get_shopping_list",
        "get_week_plan",
        "list_cookbooks",
        "preview_week_shopping",
        "propose_week_plan",
        "search_recipes",
        "validate_week_plan",
    ];

    private const string Challenge =
        $"Bearer resource_metadata=\"{StubbedWebRootSite.Origin}/.well-known/oauth-protected-resource/mcp\"";

    private static readonly DateOnly Wednesday = new(2026, 12, 9);

    private static IReadOnlyList<RecipeListing> CreateListings(params RecipeListing[] listings) =>
        listings;

    private static RecipeListing CreateRecipeListing(string title, params string[] tags) =>
        new(Guid.NewGuid(), title, McpRecipeFixtures.Day, Tags: tags);

    private static IEnumerable<string> ReadTitles(McpAnswer answer) =>
        answer
            .Structured.GetProperty("recipes")
            .EnumerateArray()
            .Select(r => r.GetProperty("title").GetString()!);

    private static PlannedMealView CreateMealView(
        DateOnly day,
        PlannedMealKind kind,
        string? title,
        string? note,
        Rational? scale = null
    )
    {
        var recipe = kind == PlannedMealKind.Recipe ? Guid.NewGuid() : (Guid?)null;
        return new PlannedMealView(
            new PlannedMeal(
                Guid.NewGuid(),
                day,
                0,
                kind,
                recipe,
                title,
                scale ?? Rational.One,
                [],
                note
            ),
            title,
            false,
            [],
            true,
            [],
            recipe
        );
    }

    [Test]
    public async Task The_tool_list_has_exactly_the_seven_read_only_tools_each_with_a_title_a_description_and_the_hints()
    {
        using var site = new McpSite();
        var token = site.IssueToken();

        var answer = await site.ListToolsAsync(token);

        var tools = answer.Result.GetProperty("tools").EnumerateArray().ToList();
        await Assert.That(answer.Response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(tools.Select(t => t.GetProperty("name").GetString()!).Order())
            .IsEquivalentTo(ReadTools);
        foreach (var tool in tools)
        {
            var name = tool.GetProperty("name").GetString()!;
            var hints = tool.GetProperty("annotations");
            await Assert.That(tool.GetProperty("title").GetString()).IsNotEmpty().Because(name);
            await Assert
                .That(tool.GetProperty("description").GetString()!.Length)
                .IsGreaterThan(40)
                .Because(name);
            await Assert
                .That(hints.GetProperty("readOnlyHint").GetBoolean())
                .IsTrue()
                .Because(name);
            await Assert
                .That(hints.GetProperty("destructiveHint").GetBoolean())
                .IsFalse()
                .Because(name);
            await Assert
                .That(hints.GetProperty("openWorldHint").GetBoolean())
                .IsFalse()
                .Because(name);
            await Assert.That(tool.TryGetProperty("outputSchema", out _)).IsTrue().Because(name);
        }
    }

    [Test]
    public async Task The_server_can_be_initialised()
    {
        using var site = new McpSite();
        var token = site.IssueToken();

        var answer = await McpWire.PostAsync(
            site.Client,
            $"Bearer {token}",
            "initialize",
            new
            {
                protocolVersion = "2025-06-18",
                capabilities = new { },
                clientInfo = new { name = "test", version = "1" },
            }
        );

        await Assert
            .That(answer.Result.GetProperty("serverInfo").GetProperty("name").GetString())
            .IsEqualTo("kung-food");
        await Assert
            .That(answer.Result.GetProperty("capabilities").TryGetProperty("tools", out _))
            .IsTrue();
    }

    [Test]
    public async Task Search_asks_the_token_s_household_for_the_words_and_answers_id_title_and_tags_as_text_and_structure()
    {
        using var site = new McpSite();
        var token = site.IssueToken();
        var pancakes = CreateRecipeListing("Buttermilk pancakes", "breakfast");
        site.Answer<ListRecipes>(Result.Ok(CreateListings(pancakes)));

        var answer = await site.CallAsync(token, "search_recipes", new { query = "pancake" });

        var asked = site.FindSent<ListRecipes>().Single();
        await Assert.That(asked.Caller.HouseholdId).IsEqualTo(site.Household);
        await Assert.That(asked.Caller.AccountId).IsEqualTo(site.Account);
        await Assert.That(asked.Search).IsEqualTo("pancake");
        await Assert.That(asked.Tags).IsNull();
        await Assert.That(answer.IsToolError).IsFalse();
        await Assert.That(answer.Text).Contains("Buttermilk pancakes");
        await Assert.That(answer.Text).Contains(pancakes.Id.ToString());
        var hit = answer.Structured.GetProperty("recipes").EnumerateArray().Single();
        await Assert.That(hit.GetProperty("id").GetGuid()).IsEqualTo(pancakes.Id);
        await Assert.That(hit.GetProperty("title").GetString()).IsEqualTo("Buttermilk pancakes");
        await Assert.That(hit.GetProperty("tags")[0].GetString()).IsEqualTo("breakfast");
        await Assert.That(answer.Structured.GetProperty("count").GetInt32()).IsEqualTo(1);
    }

    [Test]
    public async Task Search_says_where_a_match_was_when_it_was_not_in_the_title()
    {
        using var site = new McpSite();
        var token = site.IssueToken();
        site.Answer<ListRecipes>(
            Result.Ok(
                CreateListings(
                    new RecipeListing(
                        Guid.NewGuid(),
                        "Pancakes",
                        McpRecipeFixtures.Day,
                        Match: new RecipeMatch(RecipeMatchKind.Ingredient, "2 cups buttermilk")
                    )
                )
            )
        );

        var answer = await site.CallAsync(token, "search_recipes", new { query = "buttermilk" });

        var hit = answer.Structured.GetProperty("recipes")[0];
        await Assert.That(hit.GetProperty("matchedIn").GetString()).IsEqualTo("ingredient");
        await Assert
            .That(hit.GetProperty("matchedText").GetString())
            .IsEqualTo("2 cups buttermilk");
        await Assert.That(answer.Text).Contains("matched in ingredient: 2 cups buttermilk");
    }

    [Test]
    public async Task Search_passes_a_tag_on_asks_for_no_words_when_given_none_and_cuts_the_answer_to_the_limit()
    {
        using var site = new McpSite();
        var token = site.IssueToken();
        site.Answer<ListRecipes>(
            Result.Ok(
                CreateListings(
                    CreateRecipeListing("Apple pie", "dessert"),
                    CreateRecipeListing("Banana bread", "dessert")
                )
            )
        );

        var desserts = await site.CallAsync(token, "search_recipes", new { tag = "dessert" });
        var one = await site.CallAsync(token, "search_recipes", new { limit = 1 });

        var asked = site.FindSent<ListRecipes>();
        await Assert.That(asked[0].Search).IsNull();
        await Assert.That(asked[0].Tags!).IsEquivalentTo(["dessert"]);
        await Assert.That(asked[1].Tags).IsNull();
        await Assert.That(desserts.Structured.GetProperty("count").GetInt32()).IsEqualTo(2);
        await Assert.That(one.Structured.GetProperty("count").GetInt32()).IsEqualTo(1);
    }

    [Test]
    public async Task Search_answers_in_pages_that_say_how_many_recipes_there_are_and_where_the_next_page_starts()
    {
        using var site = new McpSite();
        var token = site.IssueToken();
        site.Answer<ListRecipes>(
            Result.Ok(
                CreateListings(
                    CreateRecipeListing("Apple pie"),
                    CreateRecipeListing("Banana bread"),
                    CreateRecipeListing("Carrot cake")
                )
            )
        );

        var first = await site.CallAsync(token, "search_recipes", new { limit = 2 });
        var last = await site.CallAsync(token, "search_recipes", new { limit = 2, offset = 2 });
        var past = await site.CallAsync(token, "search_recipes", new { offset = 3 });

        await Assert
            .That(ReadTitles(first))
            .IsEquivalentTo(["Apple pie", "Banana bread"], CollectionOrdering.Matching);
        await Assert.That(first.Structured.GetProperty("count").GetInt32()).IsEqualTo(2);
        await Assert.That(first.Structured.GetProperty("total").GetInt32()).IsEqualTo(3);
        await Assert.That(first.Structured.GetProperty("nextOffset").GetInt32()).IsEqualTo(2);
        await Assert.That(first.Text).Contains("Recipes 1 to 2 of 3:");
        await Assert.That(first.Text).Contains("offset 2");
        await Assert.That(ReadTitles(last)).IsEquivalentTo(["Carrot cake"]);
        await Assert.That(last.Text).Contains("3. Carrot cake");
        await Assert
            .That(last.Structured.GetProperty("nextOffset").ValueKind)
            .IsEqualTo(JsonValueKind.Null);
        await Assert.That(ReadTitles(past)).IsEmpty();
        await Assert.That(past.Structured.GetProperty("count").GetInt32()).IsEqualTo(0);
        await Assert
            .That(past.Structured.GetProperty("nextOffset").ValueKind)
            .IsEqualTo(JsonValueKind.Null);
        await Assert.That(past.Structured.GetProperty("total").GetInt32()).IsEqualTo(3);
        await Assert.That(past.Text).Contains("No more recipes: there are 3.");
    }

    [Test]
    public async Task Search_gives_each_recipe_the_time_the_recipe_list_shows()
    {
        using var site = new McpSite();
        var token = site.IssueToken();
        site.Answer<ListRecipes>(
            Result.Ok(
                CreateListings(
                    CreateRecipeListing("Bake") with
                    {
                        PrepMinutes = 20,
                        CookMinutes = 40,
                    },
                    CreateRecipeListing("Untimed")
                )
            )
        );

        var answer = await site.CallAsync(token, "search_recipes");

        var hits = answer.Structured.GetProperty("recipes");
        await Assert.That(hits[0].GetProperty("minutes").GetInt32()).IsEqualTo(60);
        await Assert.That(hits[1].GetProperty("minutes").ValueKind).IsEqualTo(JsonValueKind.Null);
        await Assert.That(answer.Text).Contains("; 60 min");
    }

    [Test]
    public async Task A_negative_offset_is_a_tool_error_and_asks_for_nothing()
    {
        using var site = new McpSite();
        var token = site.IssueToken();

        var answer = await site.CallAsync(token, "search_recipes", new { offset = -1 });

        await Assert.That(answer.IsToolError).IsTrue();
        await Assert.That(answer.Text).Contains("offset");
        await Assert.That(site.FindSent<ListRecipes>()).IsEmpty();
    }

    [Test]
    [Arguments(51)]
    [Arguments(0)]
    public async Task A_limit_outside_1_to_50_is_a_tool_error_and_asks_for_nothing(int limit)
    {
        using var site = new McpSite();
        var token = site.IssueToken();

        var answer = await site.CallAsync(token, "search_recipes", new { limit });

        await Assert.That(answer.IsToolError).IsTrue();
        await Assert.That(answer.Text).Contains("limit");
        await Assert.That(site.FindSent<ListRecipes>()).IsEmpty();
    }

    [Test]
    public async Task A_query_the_app_refuses_is_a_tool_error_that_says_how_long_it_may_be()
    {
        using var site = new McpSite();
        var token = site.IssueToken();
        site.Answer<ListRecipes>(Result.Fail<IReadOnlyList<RecipeListing>>(new SearchTooLong()));

        var answer = await site.CallAsync(token, "search_recipes", new { query = "a" });

        await Assert.That(answer.IsToolError).IsTrue();
        await Assert.That(answer.Text).Contains("200");
    }

    [Test]
    public async Task Get_recipe_asks_for_the_scale_servings_and_units_given_and_answers_the_recipe_as_the_engine_worked_it_out()
    {
        using var site = new McpSite();
        var token = site.IssueToken();
        var recipe = McpRecipeFixtures.CreatePancakes();
        site.Answer<GetScaledRecipe>(
            Result.Ok(
                McpRecipeFixtures.CreateScaledRecipe(
                    recipe,
                    "3 cups",
                    "Makes 6 servings",
                    new Rational(3, 2)
                )
            )
        );

        var scaled = await site.CallAsync(
            token,
            "get_recipe",
            new { id = recipe.Id, scale = "3/2" }
        );
        var servings = await site.CallAsync(
            token,
            "get_recipe",
            new { id = recipe.Id, servings = 6 }
        );
        var metric = await site.CallAsync(
            token,
            "get_recipe",
            new { id = recipe.Id, units = "metric" }
        );
        var weight = await site.CallAsync(
            token,
            "get_recipe",
            new { id = recipe.Id, units = "Weight" }
        );
        var plain = await site.CallAsync(token, "get_recipe", new { id = recipe.Id });

        var asked = site.FindSent<GetScaledRecipe>();
        await Assert.That(asked.All(a => a.RecipeId == recipe.Id)).IsTrue();
        await Assert.That(asked.All(a => a.Caller.HouseholdId == site.Household)).IsTrue();
        await Assert.That(asked[0].Scale).IsEqualTo("3/2");
        await Assert.That(asked[0].Servings).IsNull();
        await Assert.That(asked[1].Scale).IsNull();
        await Assert.That(asked[1].Servings).IsEqualTo("6");
        await Assert.That(asked[2].Units).IsEqualTo(RecipeUnits.Metric);
        await Assert.That(asked[3].Units).IsEqualTo(RecipeUnits.Weight);
        await Assert.That(asked[4].Units).IsEqualTo(RecipeUnits.Us);
        await Assert.That(asked[4].Scale).IsNull();
        await Assert.That(scaled.IsToolError).IsFalse();
        await Assert.That(scaled.Text).Contains("# Pancakes");
        await Assert.That(scaled.Text).Contains("Amounts scaled by 3/2, in Us units.");
        await Assert.That(scaled.Text).Contains("Makes: Makes 6 servings");
        await Assert.That(scaled.Text).Contains("- 3 cups all-purpose flour");
        await Assert.That(scaled.Text).Contains("1. Mix.");
        await Assert.That(scaled.Text).Contains("- Best warm.");
        await Assert.That(scaled.Structured.GetProperty("scale").GetString()).IsEqualTo("3/2");
        await Assert.That(scaled.Structured.GetProperty("version").GetInt32()).IsEqualTo(1);
        var line = scaled.Structured.GetProperty("ingredientGroups")[0].GetProperty("lines")[0];
        await Assert.That(line.GetProperty("amount").GetString()).IsEqualTo("3 cups");
        await Assert.That(line.GetProperty("item").GetString()).IsEqualTo("all-purpose flour");
    }

    [Test]
    public async Task A_recipe_with_estimated_weights_says_so_in_the_text_and_the_structure_and_one_without_does_not()
    {
        using var site = new McpSite();
        var token = site.IssueToken();
        var estimated = McpRecipeFixtures.CreatePancakes();
        var written = McpRecipeFixtures.CreatePancakes();
        site.Answer<GetScaledRecipe>(
            asked => asked.RecipeId == estimated.Id,
            Result.Ok(
                McpRecipeFixtures.CreateScaledRecipe(
                    estimated,
                    "~250 g",
                    units: RecipeUnits.Weight,
                    estimate: true
                )
            )
        );
        site.Answer<GetScaledRecipe>(
            asked => asked.RecipeId == written.Id,
            Result.Ok(McpRecipeFixtures.CreateScaledRecipe(written))
        );

        var weight = await site.CallAsync(
            token,
            "get_recipe",
            new { id = estimated.Id, units = "Weight" }
        );
        var plain = await site.CallAsync(token, "get_recipe", new { id = written.Id });

        await Assert.That(weight.Text).Contains("- ~250 g all-purpose flour");
        await Assert.That(weight.Text).Contains("estimate");
        await Assert
            .That(weight.Structured.GetProperty("hasEstimatedWeights").GetBoolean())
            .IsTrue();
        await Assert
            .That(plain.Structured.GetProperty("hasEstimatedWeights").GetBoolean())
            .IsFalse();
        await Assert.That(plain.Text).DoesNotContain("estimate");
    }

    [Test]
    [Arguments("not-an-id", null, "id must be a recipe id")]
    [Arguments("known", "furlongs", "units must be")]
    public async Task An_id_or_units_it_cannot_read_is_a_tool_error_that_says_what_to_do_and_asks_for_nothing(
        string id,
        string? units,
        string expected
    )
    {
        using var site = new McpSite();
        var token = site.IssueToken();
        var sent = id == "known" ? Guid.NewGuid().ToString() : id;

        var answer = await site.CallAsync(token, "get_recipe", new { id = sent, units });

        await Assert.That(answer.Response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(answer.IsToolError).IsTrue();
        await Assert.That(answer.Text.ToLowerInvariant()).Contains(expected);
        await Assert.That(site.FindSent<GetScaledRecipe>()).IsEmpty();
    }

    [Test]
    public async Task A_refusal_of_the_recipe_is_a_tool_error_that_says_what_to_do()
    {
        using var site = new McpSite();
        var token = site.IssueToken();
        (IError Refusal, string Expected)[] refusals =
        [
            (new NoSuchRecipe(), "no recipe with that id"),
            (new RecipeScaleInvalid("scale must be an amount such as 3/2"), "3/2"),
            (new RecipeScaleInvalid("servings need a recipe with a yield amount"), "yield"),
        ];

        foreach (var (refusal, expected) in refusals)
        {
            var id = Guid.NewGuid();
            site.Answer<GetScaledRecipe>(
                asked => asked.RecipeId == id,
                Result.Fail<ScaledRecipe>(refusal)
            );

            var answer = await site.CallAsync(token, "get_recipe", new { id });

            await Assert.That(answer.Response.StatusCode).IsEqualTo(HttpStatusCode.OK);
            await Assert.That(answer.IsToolError).IsTrue();
            await Assert.That(answer.Text.ToLowerInvariant()).Contains(expected);
        }
    }

    [Test]
    public async Task The_week_plan_asks_for_the_monday_of_the_date_given_and_answers_each_day_with_its_meals()
    {
        using var site = new McpSite();
        var token = site.IssueToken();
        var pancakes = CreateMealView(
            Wednesday,
            PlannedMealKind.Recipe,
            "Pancakes",
            "Double batch",
            new Rational(2)
        );
        pancakes = pancakes with
        {
            Meal = pancakes.Meal with { ShoppedScale = pancakes.Meal.Scale },
        };
        var pizza = CreateMealView(
            Wednesday.AddDays(1),
            PlannedMealKind.EatingOut,
            null,
            "Pizza night"
        );
        site.Answer<GetWeekPlan>(
            Result.Ok(new WeekPlanView(new DateOnly(2026, 12, 7), [], [pancakes, pizza], null))
        );

        var answer = await site.CallAsync(token, "get_week_plan", new { date = "2026-12-10" });

        var asked = site.FindSent<GetWeekPlan>().Single();
        await Assert.That(asked.Monday).IsEqualTo(new DateOnly(2026, 12, 7));
        await Assert.That(asked.Caller.HouseholdId).IsEqualTo(site.Household);
        await Assert.That(answer.IsToolError).IsFalse();
        await Assert
            .That(answer.Structured.GetProperty("week").GetString())
            .IsEqualTo("2026-12-07");
        var days = answer.Structured.GetProperty("days").EnumerateArray().ToList();
        await Assert.That(days.Count).IsEqualTo(7);
        await Assert.That(days[0].GetProperty("weekday").GetString()).IsEqualTo("Monday");
        var meal = days[2].GetProperty("meals")[0];
        await Assert.That(meal.GetProperty("title").GetString()).IsEqualTo("Pancakes");
        await Assert.That(meal.GetProperty("scale").GetString()).IsEqualTo("2");
        await Assert.That(meal.GetProperty("note").GetString()).IsEqualTo("Double batch");
        await Assert
            .That(days[3].GetProperty("meals")[0].GetProperty("kind").GetString())
            .IsEqualTo("eating-out");
        await Assert.That(answer.Text).Contains("Wednesday 2026-12-09");
        await Assert.That(answer.Text).Contains("Pancakes");
        await Assert.That(answer.Text).Contains("Eating out");
        await Assert.That(meal.GetProperty("putOnShoppingList").GetBoolean()).IsTrue();
        await Assert
            .That(days[3].GetProperty("meals")[0].GetProperty("putOnShoppingList").GetBoolean())
            .IsFalse();
        await Assert
            .That(answer.Text)
            .Contains($"; put on the shopping list [meal id {pancakes.Meal.Id}]");
        await Assert.That(answer.Text).Contains($"[meal id {pizza.Meal.Id}]");
    }

    [Test]
    public async Task The_week_plan_calls_a_custom_meal_by_its_title_and_unlinked_leftovers_just_leftovers()
    {
        using var site = new McpSite();
        var token = site.IssueToken();
        var custom = CreateMealView(Wednesday, PlannedMealKind.Custom, "Frozen pizza", null);
        var leftovers = CreateMealView(Wednesday.AddDays(1), PlannedMealKind.Leftovers, null, null);
        site.Answer<GetWeekPlan>(
            Result.Ok(new WeekPlanView(new DateOnly(2026, 12, 7), [], [custom, leftovers], null))
        );

        var answer = await site.CallAsync(token, "get_week_plan", new { date = "2026-12-10" });

        var days = answer.Structured.GetProperty("days").EnumerateArray().ToList();
        var first = days[2].GetProperty("meals")[0];
        await Assert.That(first.GetProperty("kind").GetString()).IsEqualTo("custom");
        await Assert.That(first.GetProperty("title").GetString()).IsEqualTo("Frozen pizza");
        var second = days[3].GetProperty("meals")[0];
        await Assert.That(second.GetProperty("kind").GetString()).IsEqualTo("leftovers");
        await Assert
            .That(second.GetProperty("title").ValueKind)
            .IsEqualTo(System.Text.Json.JsonValueKind.Null);
        await Assert.That(answer.Text).Contains("  - Frozen pizza; for everyone");
        await Assert.That(answer.Text).Contains("  - Leftovers; for everyone");
    }

    [Test]
    public async Task The_week_plan_without_a_date_asks_for_the_current_week()
    {
        using var site = new McpSite();
        var token = site.IssueToken();
        site.Answer<GetWeekPlan>(
            Result.Ok(new WeekPlanView(new DateOnly(2026, 12, 7), [], [], null))
        );

        var answer = await site.CallAsync(token, "get_week_plan");

        var asked = site.FindSent<GetWeekPlan>().Single();
        await Assert.That(answer.IsToolError).IsFalse();
        await Assert.That(asked.Monday.DayOfWeek).IsEqualTo(DayOfWeek.Monday);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        await Assert.That(asked.Monday).IsGreaterThanOrEqualTo(today.AddDays(-7));
        await Assert.That(asked.Monday).IsLessThanOrEqualTo(today);
        await Assert.That(answer.Text).Contains("Nothing is planned this week.");
    }

    [Test]
    public async Task A_date_that_is_not_a_date_is_a_tool_error_and_asks_for_nothing()
    {
        using var site = new McpSite();
        var token = site.IssueToken();

        var answer = await site.CallAsync(token, "get_week_plan", new { date = "next tuesday" });

        await Assert.That(answer.IsToolError).IsTrue();
        await Assert.That(answer.Text).Contains("yyyy-MM-dd");
        await Assert.That(site.FindSent<GetWeekPlan>()).IsEmpty();
    }

    [Test]
    public async Task A_week_the_plan_cannot_hold_is_a_tool_error_that_names_the_years()
    {
        using var site = new McpSite();
        var token = site.IssueToken();
        site.Answer<GetWeekPlan>(
            Result.Fail<WeekPlanView>(new WeekInvalid(WeekProblem.OutOfRange))
        );

        var answer = await site.CallAsync(token, "get_week_plan", new { date = "1800-01-01" });

        await Assert.That(answer.IsToolError).IsTrue();
        await Assert.That(answer.Text).Contains("1900 to 2999");
    }

    [Test]
    public async Task The_shopping_list_gives_the_items_by_aisle_with_amounts_and_checked_state_and_each_id()
    {
        using var site = new McpSite();
        var token = site.IssueToken();
        var milk = new ShoppingItem(
            Guid.NewGuid(),
            "oat-milk",
            "Oat milk",
            false,
            McpRecipeFixtures.Day,
            []
        );
        var lemons = new ShoppingItem(
            Guid.NewGuid(),
            null,
            "lemons",
            true,
            McpRecipeFixtures.Day,
            []
        );
        site.Answer<GetShoppingList>(
            Result.Ok(
                new ShoppingListView(
                    [
                        new ShoppingAisle(
                            FoodAisle.DairyAndEggs,
                            [
                                new ShoppingItemView(
                                    milk,
                                    new ShoppingAmount(
                                        [Quantity.Exact(new Rational(2), Unit.Cup)],
                                        false
                                    )
                                ),
                            ]
                        ),
                        new ShoppingAisle(
                            null,
                            [new ShoppingItemView(lemons, new ShoppingAmount([], false))]
                        ),
                    ],
                    3
                )
            )
        );

        var answer = await site.CallAsync(token, "get_shopping_list");

        var asked = site.FindSent<GetShoppingList>().Single();
        await Assert.That(asked.Caller.HouseholdId).IsEqualTo(site.Household);
        await Assert.That(answer.IsToolError).IsFalse();
        await Assert.That(answer.Structured.GetProperty("itemCount").GetInt32()).IsEqualTo(2);
        await Assert.That(answer.Structured.GetProperty("checkedCount").GetInt32()).IsEqualTo(1);
        var aisle = answer.Structured.GetProperty("aisles")[0];
        await Assert.That(aisle.GetProperty("aisle").GetString()).IsEqualTo("Dairy And Eggs");
        var item = aisle.GetProperty("items")[0];
        await Assert.That(item.GetProperty("id").GetGuid()).IsEqualTo(milk.Id);
        await Assert.That(item.GetProperty("amount").GetString()).IsEqualTo("2 cups");
        await Assert.That(item.GetProperty("checked").GetBoolean()).IsFalse();
        await Assert.That(answer.Text).Contains($"[ ] Oat milk: 2 cups [id {milk.Id}]");
        await Assert.That(answer.Text).Contains($"[x] lemons [id {lemons.Id}]");
    }

    [Test]
    public async Task Every_tool_asks_as_the_account_and_household_the_token_was_made_for()
    {
        using var site = new McpSite();
        var token = site.IssueToken();
        site.Answer<ListRecipes>(Result.Ok(CreateListings()));
        site.Answer<GetScaledRecipe>(Result.Fail<ScaledRecipe>(new NoSuchRecipe()));
        site.Answer<GetWeekPlan>(
            Result.Ok(new WeekPlanView(new DateOnly(2026, 12, 7), [], [], null))
        );
        site.Answer<ProposeWeek>(Result.Ok(new WeekProposal([])));
        site.Answer<GetShoppingList>(Result.Ok(new ShoppingListView([], 0)));

        await site.CallAsync(token, "search_recipes");
        await site.CallAsync(token, "get_recipe", new { id = Guid.NewGuid() });
        await site.CallAsync(token, "get_week_plan");
        await site.CallAsync(token, "propose_week_plan");
        await site.CallAsync(token, "get_shopping_list");

        List<Caller> callers =
        [
            site.FindSent<ListRecipes>().Single().Caller,
            site.FindSent<GetScaledRecipe>().Single().Caller,
            site.FindSent<GetWeekPlan>().Single().Caller,
            site.FindSent<ProposeWeek>().Single().Caller,
            site.FindSent<GetShoppingList>().Single().Caller,
        ];
        await Assert.That(callers.All(c => c.HouseholdId == site.Household)).IsTrue();
        await Assert.That(callers.All(c => c.AccountId == site.Account)).IsTrue();
    }

    [Test]
    public async Task No_token_is_a_401_with_a_bearer_challenge_that_names_the_protected_resource_document()
    {
        using var site = new McpSite();

        var answer = await McpWire.PostAsync(site.Client, null, "tools/list");

        await Assert.That(answer.Response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(answer.Response.Headers.WwwAuthenticate.ToString()).IsEqualTo(Challenge);
    }

    [Test]
    public async Task A_malformed_unknown_wrongly_prefixed_and_refused_token_all_get_the_same_401()
    {
        using var site = new McpSite();
        var good = site.IssueToken();
        var left = site.IssueTokenForDepartedAccount();
        string?[] bad =
        [
            "Bearer ",
            "Bearer nonsense",
            $"Bearer {AccessTokenRules.GenerateSecret()}",
            $"Bearer {good}x",
            $"Basic {good}",
            good,
            $"Bearer {left}",
        ];

        var answers = new List<McpAnswer>();
        foreach (var header in bad)
            answers.Add(await McpWire.PostAsync(site.Client, header, "tools/list"));
        var works = await site.ListToolsAsync(good);

        foreach (var answer in answers)
        {
            await Assert.That(answer.Response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
            await Assert
                .That(answer.Response.Headers.WwwAuthenticate.ToString())
                .IsEqualTo(Challenge);
            await Assert.That(RemoveTraceId(answer.Body)).IsEqualTo(RemoveTraceId(answers[0].Body));
        }
        await Assert.That(works.Response.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    public async Task A_token_is_resolved_by_its_secret_alone_trimmed_of_the_bearer_prefix()
    {
        using var site = new McpSite();
        var token = site.IssueToken();

        await site.ListToolsAsync(token);

        await Assert
            .That(site.FindSent<ResolveAccessToken>().Select(r => r.Secret))
            .Contains(token);
    }

    [Test]
    public async Task A_signed_in_session_alone_never_authenticates_mcp()
    {
        using var site = new McpSite();
        site.Client.DefaultRequestHeaders.Add(
            TestAccountAuthentication.Header,
            site.Account.ToString()
        );

        var answer = await McpWire.PostAsync(site.Client, null, "tools/list");
        var call = await McpWire.PostAsync(
            site.Client,
            null,
            "tools/call",
            new { name = "get_shopping_list", arguments = new { } }
        );

        await Assert.That(answer.Response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(answer.Response.Headers.WwwAuthenticate.ToString()).IsEqualTo(Challenge);
        await Assert.That(call.Response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(site.FindSent<GetShoppingList>()).IsEmpty();
    }

    [Test]
    public async Task A_token_does_not_open_the_api_and_a_get_of_mcp_is_not_the_web_apps_page()
    {
        using var site = new McpSite();
        var token = site.IssueToken();
        using var api = new HttpRequestMessage(
            HttpMethod.Get,
            $"/api/households/{site.Household}/recipes"
        );
        api.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var apiAnswer = await site.Client.SendAsync(api);
        var get = await site.Client.GetAsync("/mcp");

        await Assert.That(apiAnswer.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(await get.Content.ReadAsStringAsync()).DoesNotContain("<div id=\"app\">");
    }

    private static string RemoveTraceId(string body) =>
        System.Text.RegularExpressions.Regex.Replace(body, "\"traceId\":\"[^\"]*\"", "");
}
