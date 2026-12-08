using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Aspire.Hosting.Testing;
using KungFood.Integration.Tests.Households;
using KungFood.Integration.Tests.Passkeys;

namespace KungFood.Integration.Tests.Recipes;

public class RecipesOverTheApi
{
    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task A_recipe_reads_back_with_its_groups_lines_and_steps_in_order()
    {
        using var browser = NewBrowser();
        await Register(browser, "Sam");
        var household = await HouseholdOf(browser);

        var created = await browser.Post(
            $"/api/households/{household}/recipes",
            new
            {
                title = "Pancakes",
                ingredientGroups = new object[]
                {
                    new
                    {
                        name = "Batter",
                        lines = new object[]
                        {
                            new
                            {
                                text = "1 1/2 cups flour, sifted",
                                quantity = new { numerator = 3, denominator = 2 },
                                unit = "cup",
                                food = "flour",
                                note = "sifted",
                            },
                            new { text = "2 eggs" },
                        },
                    },
                    new
                    {
                        name = "Topping",
                        lines = new object[]
                        {
                            new
                            {
                                text = "1/3 cup syrup",
                                quantity = new { numerator = 1, denominator = 3 },
                                unit = "cup",
                                food = "syrup",
                            },
                        },
                    },
                },
                stepGroups = new object[]
                {
                    new { name = "Mix", steps = new[] { "Whisk.", "Rest." } },
                    new { name = "Cook", steps = new[] { "Heat the pan.", "Flip." } },
                },
            }
        );
        var made = (await created.Content.ReadFromJsonAsync<JsonElement>());
        var recipeId = made.GetProperty("id").GetGuid();
        var read = await browser.Get($"/api/households/{household}/recipes/{recipeId}");
        var listed = await browser.Get($"/api/households/{household}/recipes");

        await Assert.That(created.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert
            .That(created.Headers.Location?.AbsolutePath)
            .IsEqualTo($"/api/households/{household}/recipes/{recipeId}");
        await Assert.That(read.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var recipe = await read.Content.ReadFromJsonAsync<JsonElement>();
        var groups = recipe.GetProperty("ingredientGroups").EnumerateArray().ToList();
        await Assert.That(recipe.GetProperty("title").GetString()).IsEqualTo("Pancakes");
        await Assert
            .That(string.Join("|", groups.Select(g => g.GetProperty("name").GetString())))
            .IsEqualTo("Batter|Topping");
        await Assert
            .That(
                string.Join(
                    "|",
                    groups.SelectMany(g =>
                        g.GetProperty("lines")
                            .EnumerateArray()
                            .Select(l => l.GetProperty("text").GetString())
                    )
                )
            )
            .IsEqualTo("1 1/2 cups flour, sifted|2 eggs|1/3 cup syrup");
        await Assert
            .That(
                string.Join(
                    "|",
                    recipe
                        .GetProperty("stepGroups")
                        .EnumerateArray()
                        .SelectMany(g =>
                            g.GetProperty("steps")
                                .EnumerateArray()
                                .Select(s => s.GetProperty("text").GetString())
                        )
                )
            )
            .IsEqualTo("Whisk.|Rest.|Heat the pan.|Flip.");

        var flour = groups[0].GetProperty("lines")[0];
        await Assert
            .That(flour.GetProperty("quantity").GetProperty("numerator").GetInt64())
            .IsEqualTo(3);
        await Assert
            .That(flour.GetProperty("quantity").GetProperty("denominator").GetInt64())
            .IsEqualTo(2);
        await Assert.That(flour.GetProperty("unit").GetString()).IsEqualTo("cup");
        await Assert.That(flour.GetProperty("food").GetString()).IsEqualTo("flour");
        await Assert.That(flour.GetProperty("note").GetString()).IsEqualTo("sifted");
        var syrup = groups[1].GetProperty("lines")[0].GetProperty("quantity");
        await Assert.That(syrup.GetProperty("numerator").GetInt64()).IsEqualTo(1);
        await Assert.That(syrup.GetProperty("denominator").GetInt64()).IsEqualTo(3);
        var eggs = groups[0].GetProperty("lines")[1];
        await Assert.That(eggs.GetProperty("quantity").ValueKind).IsEqualTo(JsonValueKind.Null);
        var items = (await listed.Content.ReadFromJsonAsync<JsonElement>())
            .EnumerateArray()
            .ToList();
        await Assert
            .That(items.Select(i => i.GetProperty("id").GetGuid()))
            .IsEquivalentTo([recipeId]);
    }

    [Test]
    public async Task A_recipe_with_no_title_is_refused_with_a_problem_naming_the_field()
    {
        using var browser = NewBrowser();
        await Register(browser, "Sam");
        var household = await HouseholdOf(browser);

        var refused = await browser.Post(
            $"/api/households/{household}/recipes",
            new { title = " ", ingredientGroups = Array.Empty<object>() }
        );
        var badUnit = await browser.Post(
            $"/api/households/{household}/recipes",
            new
            {
                title = "Soup",
                ingredientGroups = new[]
                {
                    new
                    {
                        name = (string?)null,
                        lines = new[] { new { text = "a pinch", unit = "pinch" } },
                    },
                },
            }
        );

        await AssertProblem(refused, HttpStatusCode.BadRequest, "recipe-invalid", "title");
        await AssertProblem(
            badUnit,
            HttpStatusCode.BadRequest,
            "recipe-invalid",
            "ingredientGroups[0].lines[0].unit"
        );
        await Assert.That((await List(browser, household)).Count).IsEqualTo(0);
    }

    [Test]
    public async Task Another_household_neither_sees_nor_reads_the_recipe()
    {
        using var samsBrowser = NewBrowser();
        using var alexsBrowser = NewBrowser();
        await Register(samsBrowser, "Sam");
        await Register(alexsBrowser, "Alex");
        var samsHousehold = await HouseholdOf(samsBrowser);
        var alexsHousehold = await HouseholdOf(alexsBrowser);
        var created = await samsBrowser.Post(
            $"/api/households/{samsHousehold}/recipes",
            new { title = "Chili" }
        );
        var recipeId = (await created.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("id")
            .GetGuid();

        var listSamsAsAlex = await alexsBrowser.Get($"/api/households/{samsHousehold}/recipes");
        var readFromSams = await alexsBrowser.Get(
            $"/api/households/{samsHousehold}/recipes/{recipeId}"
        );
        var createInSams = await alexsBrowser.Post(
            $"/api/households/{samsHousehold}/recipes",
            new { title = "Intruder" }
        );
        var readThroughOwn = await alexsBrowser.Get(
            $"/api/households/{alexsHousehold}/recipes/{recipeId}"
        );

        await AssertProblem(listSamsAsAlex, HttpStatusCode.NotFound, "no-such-household");
        await AssertProblem(readFromSams, HttpStatusCode.NotFound, "no-such-household");
        await AssertProblem(createInSams, HttpStatusCode.NotFound, "no-such-household");
        await AssertProblem(readThroughOwn, HttpStatusCode.NotFound, "no-such-recipe");
        await Assert.That(await List(alexsBrowser, alexsHousehold)).IsEmpty();
        await Assert.That((await List(samsBrowser, samsHousehold)).Count).IsEqualTo(1);
    }

    [Test]
    public async Task A_signed_out_request_for_recipes_is_refused()
    {
        using var browser = NewBrowser();

        var list = await browser.Get($"/api/households/{Guid.NewGuid()}/recipes");
        var create = await browser.Post(
            $"/api/households/{Guid.NewGuid()}/recipes",
            new { title = "Chili" }
        );

        await Assert.That(list.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(create.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }

    private static async Task AssertProblem(
        HttpResponseMessage response,
        HttpStatusCode status,
        string slug,
        string? field = null
    )
    {
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();

        await Assert.That(response.StatusCode).IsEqualTo(status);
        await Assert
            .That(response.Content.Headers.ContentType?.MediaType)
            .IsEqualTo("application/problem+json");
        await Assert
            .That(problem.GetProperty("type").GetString())
            .IsEqualTo($"urn:kungfood:problem:{slug}");
        if (field is not null)
        {
            await Assert.That(problem.GetProperty("field").GetString()).IsEqualTo(field);
            await Assert.That(problem.GetProperty("detail").GetString()).Contains(field);
        }
    }

    private static async Task<Guid> HouseholdOf(Browser browser)
    {
        var response = await browser.Get("/api/households");
        return (await response.Content.ReadFromJsonAsync<List<HouseholdBody>>())!.Single().Id;
    }

    private static async Task<List<JsonElement>> List(Browser browser, Guid household)
    {
        var response = await browser.Get($"/api/households/{household}/recipes");
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<List<JsonElement>>())!;
    }

    private Browser NewBrowser() => new(System.App.GetEndpoint("web", "http"));

    private static async Task Register(Browser browser, string displayName)
    {
        var passkey = new SoftwareAuthenticator();
        var begin = await browser.Post(
            "/api/auth/register/begin",
            new
            {
                email = $"{displayName.ToLowerInvariant().Replace(' ', '.')}.{Guid.NewGuid():N}@example.com",
                displayName,
            }
        );
        await Assert.That(begin.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var finish = await browser.Post(
            "/api/auth/register/finish",
            passkey.Register(await begin.Content.ReadAsStringAsync(), browser.Origin)
        );
        await Assert.That(finish.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }
}
