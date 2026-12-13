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
                    new
                    {
                        name = "Mix",
                        steps = new[] { new { text = "Whisk." }, new { text = "Rest." } },
                    },
                    new
                    {
                        name = "Cook",
                        steps = new[] { new { text = "Heat the pan." }, new { text = "Flip." } },
                    },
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
    public async Task A_range_quantity_reads_back_as_the_same_range()
    {
        using var browser = NewBrowser();
        await Register(browser, "Sam");
        var household = await HouseholdOf(browser);

        var created = await browser.Post(
            $"/api/households/{household}/recipes",
            new
            {
                title = "Dressing",
                ingredientGroups = new[]
                {
                    new
                    {
                        name = (string?)null,
                        lines = new object[]
                        {
                            new
                            {
                                text = "1-2 tbsp oil",
                                quantity = new { numerator = 1, denominator = 1 },
                                quantityTo = new { numerator = 2, denominator = 1 },
                                unit = "tbsp",
                                food = "oil",
                            },
                            new
                            {
                                text = "1/3 to 2/3 cup milk",
                                quantity = new { numerator = 1, denominator = 3 },
                                quantityTo = new { numerator = 2, denominator = 3 },
                                unit = "cup",
                            },
                        },
                    },
                },
            }
        );
        var recipeId = (await created.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("id")
            .GetGuid();
        var read = await browser.Get($"/api/households/{household}/recipes/{recipeId}");

        await Assert.That(created.StatusCode).IsEqualTo(HttpStatusCode.Created);
        var lines = (await read.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("ingredientGroups")[0]
            .GetProperty("lines");
        await Assert.That(Fraction(lines[0], "quantity")).IsEqualTo("1/1");
        await Assert.That(Fraction(lines[0], "quantityTo")).IsEqualTo("2/1");
        await Assert.That(Fraction(lines[1], "quantity")).IsEqualTo("1/3");
        await Assert.That(Fraction(lines[1], "quantityTo")).IsEqualTo("2/3");
    }

    [Test]
    public async Task An_update_replaces_the_recipe_keeping_the_ids_it_names()
    {
        using var browser = NewBrowser();
        await Register(browser, "Sam");
        var household = await HouseholdOf(browser);
        var made = await CreateTwoGroupRecipe(browser, household);
        var url = $"/api/households/{household}/recipes/{made.GetProperty("id").GetGuid()}";
        var batter = made.GetProperty("ingredientGroups")[0];
        var topping = made.GetProperty("ingredientGroups")[1];
        var eggs = batter.GetProperty("lines")[0];
        var milk = batter.GetProperty("lines")[1];
        var mix = made.GetProperty("stepGroups")[0];

        var updated = await browser.Put(
            url,
            new
            {
                version = made.GetProperty("version").GetInt32(),
                title = "Better pancakes",
                ingredientGroups = new object[]
                {
                    new
                    {
                        id = topping.GetProperty("id").GetGuid(),
                        name = "Topping",
                        lines = new object[]
                        {
                            new
                            {
                                id = eggs.GetProperty("id").GetGuid(),
                                text = "2 eggs",
                                quantity = new { numerator = 2, denominator = 1 },
                                food = "eggs",
                            },
                            new
                            {
                                text = "1-2 tbsp sugar",
                                quantity = new { numerator = 1, denominator = 1 },
                                quantityTo = new { numerator = 2, denominator = 1 },
                                unit = "tbsp",
                                food = "sugar",
                            },
                        },
                    },
                    new
                    {
                        id = batter.GetProperty("id").GetGuid(),
                        name = "Batter",
                        lines = Array.Empty<object>(),
                    },
                },
                stepGroups = new object[]
                {
                    new
                    {
                        id = mix.GetProperty("id").GetGuid(),
                        name = "Mix",
                        steps = new object[]
                        {
                            new { text = "Sift first." },
                            new
                            {
                                id = mix.GetProperty("steps")[0].GetProperty("id").GetGuid(),
                                text = "Whisk.",
                            },
                        },
                    },
                },
            }
        );

        await Assert.That(updated.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var returned = await updated.Content.ReadFromJsonAsync<JsonElement>();
        var read = await (await browser.Get(url)).Content.ReadFromJsonAsync<JsonElement>();
        foreach (var recipe in new[] { returned, read })
        {
            await Assert.That(recipe.GetProperty("title").GetString()).IsEqualTo("Better pancakes");
            await Assert.That(recipe.GetProperty("version").GetInt32()).IsEqualTo(2);
            var groups = recipe.GetProperty("ingredientGroups");
            var lines = groups[0].GetProperty("lines");
            await Assert
                .That(groups[0].GetProperty("id").GetGuid())
                .IsEqualTo(topping.GetProperty("id").GetGuid());
            await Assert
                .That(lines[0].GetProperty("id").GetGuid())
                .IsEqualTo(eggs.GetProperty("id").GetGuid());
            await Assert
                .That(lines[1].GetProperty("id").GetGuid())
                .IsNotEqualTo(milk.GetProperty("id").GetGuid());
            await Assert.That(Fraction(lines[1], "quantityTo")).IsEqualTo("2/1");
            await Assert.That(groups[1].GetProperty("lines").GetArrayLength()).IsEqualTo(0);
            var steps = recipe.GetProperty("stepGroups")[0].GetProperty("steps");
            await Assert.That(steps[0].GetProperty("text").GetString()).IsEqualTo("Sift first.");
            await Assert
                .That(steps[1].GetProperty("id").GetGuid())
                .IsEqualTo(mix.GetProperty("steps")[0].GetProperty("id").GetGuid());
        }
    }

    [Test]
    public async Task An_update_that_is_stale_not_valid_or_for_another_household_is_refused_and_changes_nothing()
    {
        using var samsBrowser = NewBrowser();
        using var alexsBrowser = NewBrowser();
        await Register(samsBrowser, "Sam");
        await Register(alexsBrowser, "Alex");
        var household = await HouseholdOf(samsBrowser);
        var alexsHousehold = await HouseholdOf(alexsBrowser);
        var made = await CreateTwoGroupRecipe(samsBrowser, household);
        var recipeId = made.GetProperty("id").GetGuid();
        var url = $"/api/households/{household}/recipes/{recipeId}";
        var version = made.GetProperty("version").GetInt32();
        await Assert.That(version).IsEqualTo(1);

        var first = await samsBrowser.Put(url, new { version, title = "Second" });
        var stale = await samsBrowser.Put(url, new { version, title = "Third" });
        var noVersion = await samsBrowser.Put(url, new { title = "Third" });
        var noTitle = await samsBrowser.Put(url, new { version = 2, title = " " });
        var foreignId = await samsBrowser.Put(
            url,
            new
            {
                version = 2,
                title = "Third",
                ingredientGroups = new[] { new { id = Guid.NewGuid(), name = "Ghost" } },
            }
        );
        var asAlex = await alexsBrowser.Put(
            $"/api/households/{alexsHousehold}/recipes/{recipeId}",
            new { version = 2, title = "Mine" }
        );
        var intoSams = await alexsBrowser.Put(url, new { version = 2, title = "Mine" });

        await Assert.That(first.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await AssertProblem(stale, HttpStatusCode.Conflict, "recipe-changed");
        await AssertProblem(noVersion, HttpStatusCode.BadRequest, "recipe-invalid", "version");
        await AssertProblem(noTitle, HttpStatusCode.BadRequest, "recipe-invalid", "title");
        await AssertProblem(
            foreignId,
            HttpStatusCode.BadRequest,
            "recipe-invalid",
            "ingredientGroups[0].id"
        );
        await AssertProblem(asAlex, HttpStatusCode.NotFound, "no-such-recipe");
        await AssertProblem(intoSams, HttpStatusCode.NotFound, "no-such-household");
        var read = await (await samsBrowser.Get(url)).Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(read.GetProperty("title").GetString()).IsEqualTo("Second");
        await Assert.That(read.GetProperty("version").GetInt32()).IsEqualTo(2);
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
        var versions = await browser.Get(
            $"/api/households/{Guid.NewGuid()}/recipes/{Guid.NewGuid()}/versions"
        );
        var create = await browser.Post(
            $"/api/households/{Guid.NewGuid()}/recipes",
            new { title = "Chili" }
        );

        await Assert.That(list.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(create.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(versions.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }

    [Test]
    public async Task Every_save_is_a_version_that_lists_explains_and_restores()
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
                                text = "2 cups flour",
                                quantity = new { numerator = 2, denominator = 1 },
                                unit = "cup",
                                food = "flour",
                            },
                        },
                    },
                },
            }
        );
        var made = await created.Content.ReadFromJsonAsync<JsonElement>();
        var recipeId = made.GetProperty("id").GetGuid();
        var group = made.GetProperty("ingredientGroups")[0];
        var url = $"/api/households/{household}/recipes/{recipeId}";
        object Batter(string text, int numerator, int denominator) =>
            new
            {
                id = group.GetProperty("id").GetGuid(),
                name = "Batter",
                lines = new object[]
                {
                    new
                    {
                        id = group.GetProperty("lines")[0].GetProperty("id").GetGuid(),
                        text,
                        quantity = new { numerator, denominator },
                        unit = "cup",
                        food = "flour",
                    },
                },
            };
        await browser.Put(
            url,
            new
            {
                version = 1,
                title = "Pancakes",
                ingredientGroups = new[] { Batter("2 1/2 cups flour", 5, 2) },
            }
        );
        await browser.Put(
            url,
            new
            {
                version = 2,
                title = "Fluffy pancakes",
                ingredientGroups = new[] { Batter("2 1/2 cups flour", 5, 2) },
            }
        );

        var listed = await (
            await browser.Get($"{url}/versions")
        ).Content.ReadFromJsonAsync<JsonElement>();
        var amount = await browser.Get($"{url}/versions/2/changes?since=1");
        var changes = (await amount.Content.ReadFromJsonAsync<JsonElement>())
            .EnumerateArray()
            .ToList();
        var restored = await browser.Post($"{url}/versions/1/restore", new { version = 3 });
        var afterRestore = await restored.Content.ReadFromJsonAsync<JsonElement>();
        var relisted = await (
            await browser.Get($"{url}/versions")
        ).Content.ReadFromJsonAsync<JsonElement>();
        var back = await (
            await browser.Get($"{url}/versions/4/changes?since=1")
        ).Content.ReadFromJsonAsync<JsonElement>();

        await Assert
            .That(listed.EnumerateArray().Select(v => v.GetProperty("version").GetInt32()))
            .IsEquivalentTo([3, 2, 1]);
        await Assert
            .That(listed.EnumerateArray().Select(v => v.GetProperty("savedByName").GetString()!))
            .IsEquivalentTo(["Sam", "Sam", "Sam"]);
        await Assert
            .That(listed[0].GetProperty("savedAt").GetDateTimeOffset())
            .IsGreaterThanOrEqualTo(listed[2].GetProperty("savedAt").GetDateTimeOffset());
        var amountChange = changes.Single(c =>
            c.GetProperty("kind").GetString() == "IngredientAmountChanged"
        );
        await Assert
            .That(changes.Select(c => c.GetProperty("kind").GetString()!))
            .IsEquivalentTo(["IngredientAmountChanged", "IngredientTextChanged"]);
        await Assert
            .That(Fraction(amountChange.GetProperty("previousLine"), "quantity"))
            .IsEqualTo("2/1");
        await Assert.That(Fraction(amountChange.GetProperty("line"), "quantity")).IsEqualTo("5/2");
        await Assert.That(restored.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(afterRestore.GetProperty("version").GetInt32()).IsEqualTo(4);
        await Assert.That(afterRestore.GetProperty("title").GetString()).IsEqualTo("Pancakes");
        await Assert
            .That(afterRestore.GetProperty("ingredientGroups")[0].GetProperty("id").GetGuid())
            .IsEqualTo(group.GetProperty("id").GetGuid());
        await Assert
            .That(
                Fraction(
                    afterRestore.GetProperty("ingredientGroups")[0].GetProperty("lines")[0],
                    "quantity"
                )
            )
            .IsEqualTo("2/1");
        await Assert.That(relisted.GetArrayLength()).IsEqualTo(4);
        await Assert.That(back.GetArrayLength()).IsEqualTo(0);
    }

    [Test]
    public async Task A_yield_times_and_notes_round_trip_through_versions_and_restore()
    {
        using var browser = NewBrowser();
        await Register(browser, "Sam");
        var household = await HouseholdOf(browser);
        var created = await browser.Post(
            $"/api/households/{household}/recipes",
            new
            {
                title = "Pancakes",
                yield = new
                {
                    amount = new { numerator = 3, denominator = 2 },
                    amountTo = new { numerator = 2, denominator = 1 },
                    unit = "dozen",
                },
                prepMinutes = 10,
                cookMinutes = 20,
                notes = new[] { "Rest the batter.", "Keeps two days." },
            }
        );
        var made = await created.Content.ReadFromJsonAsync<JsonElement>();
        var url = $"/api/households/{household}/recipes/{made.GetProperty("id").GetGuid()}";
        var read = await (await browser.Get(url)).Content.ReadFromJsonAsync<JsonElement>();
        await browser.Put(
            url,
            new
            {
                version = 1,
                title = "Pancakes",
                totalMinutes = 45,
                notes = new[] { "Keeps two days." },
            }
        );
        var changes = (
            await (
                await browser.Get($"{url}/versions/2/changes?since=1")
            ).Content.ReadFromJsonAsync<JsonElement>()
        )
            .EnumerateArray()
            .Select(c => c.GetProperty("kind").GetString()!)
            .ToList();
        var restored = await (
            await browser.Post($"{url}/versions/1/restore", new { version = 2 })
        ).Content.ReadFromJsonAsync<JsonElement>();

        await Assert.That(created.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(Fraction(read.GetProperty("yield"), "amount")).IsEqualTo("3/2");
        await Assert.That(Fraction(read.GetProperty("yield"), "amountTo")).IsEqualTo("2/1");
        await Assert
            .That(read.GetProperty("yield").GetProperty("unit").GetString())
            .IsEqualTo("dozen");
        await Assert.That(read.GetProperty("prepMinutes").GetInt32()).IsEqualTo(10);
        await Assert.That(read.GetProperty("cookMinutes").GetInt32()).IsEqualTo(20);
        await Assert
            .That(read.GetProperty("notes").EnumerateArray().Select(n => n.GetString()!))
            .IsEquivalentTo(["Rest the batter.", "Keeps two days."]);
        await Assert
            .That(changes)
            .IsEquivalentTo([
                "YieldChanged",
                "PrepTimeChanged",
                "CookTimeChanged",
                "TotalTimeChanged",
                "NoteRemoved",
            ]);
        await Assert.That(restored.GetProperty("version").GetInt32()).IsEqualTo(3);
        await Assert.That(Fraction(restored.GetProperty("yield"), "amount")).IsEqualTo("3/2");
        await Assert.That(restored.GetProperty("prepMinutes").GetInt32()).IsEqualTo(10);
        await Assert
            .That(
                restored.TryGetProperty("totalMinutes", out var total)
                    && total.ValueKind != JsonValueKind.Null
            )
            .IsFalse();
        await Assert
            .That(restored.GetProperty("yield").GetProperty("unit").GetString())
            .IsEqualTo("dozen");
        await Assert.That(restored.GetProperty("cookMinutes").GetInt32()).IsEqualTo(20);
        await Assert
            .That(restored.GetProperty("notes").EnumerateArray().Select(n => n.GetString()!))
            .IsEquivalentTo(["Rest the batter.", "Keeps two days."]);
    }

    [Test]
    public async Task The_history_endpoints_refuse_a_missing_version_a_stale_restore_and_another_household()
    {
        using var samsBrowser = NewBrowser();
        using var alexsBrowser = NewBrowser();
        await Register(samsBrowser, "Sam");
        await Register(alexsBrowser, "Alex");
        var household = await HouseholdOf(samsBrowser);
        var alexsHousehold = await HouseholdOf(alexsBrowser);
        var made = await CreateTwoGroupRecipe(samsBrowser, household);
        var recipeId = made.GetProperty("id").GetGuid();
        var url = $"/api/households/{household}/recipes/{recipeId}";
        await samsBrowser.Put(url, new { version = 1, title = "Second" });

        var unknownChange = await samsBrowser.Get($"{url}/versions/2/changes?since=99");
        var noSince = await samsBrowser.Get($"{url}/versions/2/changes");
        var unknownRestore = await samsBrowser.Post(
            $"{url}/versions/99/restore",
            new { version = 2 }
        );
        var stale = await samsBrowser.Post($"{url}/versions/1/restore", new { version = 1 });
        var unversioned = await samsBrowser.Post($"{url}/versions/1/restore", new { });
        var missingRecipe = await samsBrowser.Get(
            $"/api/households/{household}/recipes/{Guid.NewGuid()}/versions"
        );
        var asAlex = await alexsBrowser.Get(
            $"/api/households/{alexsHousehold}/recipes/{recipeId}/versions"
        );
        var intoSams = await alexsBrowser.Post($"{url}/versions/1/restore", new { version = 2 });

        await AssertProblem(unknownChange, HttpStatusCode.NotFound, "no-such-recipe-version");
        await Assert.That(noSince.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await AssertProblem(unknownRestore, HttpStatusCode.NotFound, "no-such-recipe-version");
        await AssertProblem(stale, HttpStatusCode.Conflict, "recipe-changed");
        await AssertProblem(unversioned, HttpStatusCode.BadRequest, "recipe-invalid", "version");
        await AssertProblem(missingRecipe, HttpStatusCode.NotFound, "no-such-recipe");
        await AssertProblem(asAlex, HttpStatusCode.NotFound, "no-such-recipe");
        await AssertProblem(intoSams, HttpStatusCode.NotFound, "no-such-household");
        var read = await (await samsBrowser.Get(url)).Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(read.GetProperty("version").GetInt32()).IsEqualTo(2);
    }

    [Test]
    public async Task A_step_links_a_line_by_ref_then_by_id_and_a_line_of_another_recipe_is_refused()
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
                    new { lines = new object[] { new { text = "2 eggs", @ref = "eggs" } } },
                },
                stepGroups = new object[]
                {
                    new
                    {
                        steps = new object[]
                        {
                            new
                            {
                                text = "Whisk the eggs.",
                                links = new[]
                                {
                                    new
                                    {
                                        lineRef = "eggs",
                                        start = 10,
                                        length = 4,
                                    },
                                },
                            },
                        },
                    },
                },
            }
        );
        var made = await created.Content.ReadFromJsonAsync<JsonElement>();
        var url = $"/api/households/{household}/recipes/{made.GetProperty("id").GetGuid()}";
        var eggs = made.GetProperty("ingredientGroups")[0]
            .GetProperty("lines")[0]
            .GetProperty("id");
        var step = made.GetProperty("stepGroups")[0].GetProperty("steps")[0];
        var other = await (
            await browser.Post(
                $"/api/households/{household}/recipes",
                new
                {
                    title = "Waffles",
                    ingredientGroups = new object[]
                    {
                        new { lines = new object[] { new { text = "batter" } } },
                    },
                }
            )
        ).Content.ReadFromJsonAsync<JsonElement>();
        var foreign = other
            .GetProperty("ingredientGroups")[0]
            .GetProperty("lines")[0]
            .GetProperty("id");

        object Update(object link) =>
            new
            {
                version = 1,
                title = "Pancakes",
                ingredientGroups = new object[]
                {
                    new
                    {
                        id = made.GetProperty("ingredientGroups")[0].GetProperty("id"),
                        lines = new object[] { new { id = eggs, text = "2 eggs" } },
                    },
                },
                stepGroups = new object[]
                {
                    new
                    {
                        id = made.GetProperty("stepGroups")[0].GetProperty("id"),
                        steps = new object[]
                        {
                            new
                            {
                                id = step.GetProperty("id"),
                                text = "Whisk the eggs.",
                                links = new[] { link },
                            },
                        },
                    },
                },
            };

        var refused = await browser.Put(
            url,
            Update(
                new
                {
                    lineId = foreign,
                    start = 10,
                    length = 4,
                }
            )
        );
        var kept = await browser.Put(
            url,
            Update(
                new
                {
                    lineId = eggs,
                    start = 10,
                    length = 4,
                }
            )
        );

        await Assert.That(created.StatusCode).IsEqualTo(HttpStatusCode.Created);
        var link = step.GetProperty("links")[0];
        await Assert.That(link.GetProperty("lineId").GetGuid()).IsEqualTo(eggs.GetGuid());
        await Assert.That(link.GetProperty("start").GetInt32()).IsEqualTo(10);
        await Assert.That(link.GetProperty("length").GetInt32()).IsEqualTo(4);
        await AssertProblem(
            refused,
            HttpStatusCode.BadRequest,
            "recipe-invalid",
            "stepGroups[0].steps[0].links[0].lineId"
        );
        await Assert.That(kept.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var read = await (await browser.Get(url)).Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(read.GetProperty("version").GetInt32()).IsEqualTo(2);
        await Assert
            .That(
                read.GetProperty("stepGroups")[0]
                    .GetProperty("steps")[0]
                    .GetProperty("links")
                    .GetArrayLength()
            )
            .IsEqualTo(1);
    }

    [Test]
    public async Task Tags_round_trip_through_versions_and_restore_and_filter_and_count_over_the_api()
    {
        using var browser = NewBrowser();
        await Register(browser, "Sam");
        var household = await HouseholdOf(browser);
        var recipes = $"/api/households/{household}/recipes";
        var chili = await (
            await browser.Post(
                recipes,
                new { title = "Lentil Chili", tags = new[] { "Weeknight", "Crème", "spicy" } }
            )
        ).Content.ReadFromJsonAsync<JsonElement>();
        await browser.Post(recipes, new { title = "Stew", tags = new[] { "weeknight" } });
        await browser.Post(recipes, new { title = "Toast" });
        var url = $"{recipes}/{chili.GetProperty("id").GetGuid()}";

        var filtered = await Titles(browser, $"{recipes}?tag=WEEKNIGHT");
        var both = await Titles(browser, $"{recipes}?tag=weeknight&tag=CREME");
        var withSearch = await Titles(browser, $"{recipes}?q=lentl&tag=weeknight");
        var tooMany = await browser.Get(
            $"{recipes}?{string.Join("&", Enumerable.Range(0, 11).Select(i => $"tag=t{i}"))}"
        );
        var counts = await (await browser.Get($"{recipes}/tags")).Content.ReadFromJsonAsync<
            List<JsonElement>
        >();
        await browser.Put(
            url,
            new
            {
                version = 1,
                title = "Lentil Chili",
                tags = new[] { "spicy" },
            }
        );
        var changes = (
            await (
                await browser.Get($"{url}/versions/2/changes?since=1")
            ).Content.ReadFromJsonAsync<JsonElement>()
        )
            .EnumerateArray()
            .Select(c => $"{c.GetProperty("kind").GetString()} {c.GetProperty("tag").GetString()}")
            .ToList();
        var restored = await (
            await browser.Post($"{url}/versions/1/restore", new { version = 2 })
        ).Content.ReadFromJsonAsync<JsonElement>();
        var invalid = await browser.Post(recipes, new { title = "x", tags = new[] { "a, b" } });

        await Assert.That(filtered).IsEquivalentTo(["Lentil Chili", "Stew"]);
        await Assert.That(both).IsEquivalentTo(["Lentil Chili"]);
        await Assert.That(withSearch).IsEquivalentTo(["Lentil Chili"]);
        await AssertProblem(tooMany, HttpStatusCode.BadRequest, "recipe-tag-filter-too-many");
        await Assert
            .That(
                string.Join(
                    ", ",
                    counts!.Select(t =>
                        $"{t.GetProperty("label").GetString()} {t.GetProperty("count").GetInt32()}"
                    )
                )
            )
            .IsEqualTo("weeknight 2, Crème 1, spicy 1");
        await Assert.That(changes).IsEquivalentTo(["TagRemoved Weeknight", "TagRemoved Crème"]);
        await Assert
            .That(
                string.Join(
                    "|",
                    restored.GetProperty("tags").EnumerateArray().Select(t => t.GetString()!)
                )
            )
            .IsEqualTo("Weeknight|Crème|spicy");
        await AssertProblem(invalid, HttpStatusCode.BadRequest, "recipe-tag-invalid", "tags[0]");
    }

    private static async Task<List<string>> Titles(Browser browser, string url)
    {
        var response = await browser.Get(url);
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        return
        [
            .. (await response.Content.ReadFromJsonAsync<List<JsonElement>>())!.Select(r =>
                r.GetProperty("title").GetString()!
            ),
        ];
    }

    private static async Task<JsonElement> CreateTwoGroupRecipe(Browser browser, Guid household)
    {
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
                            new { text = "2 eggs" },
                            new { text = "1 cup milk" },
                        },
                    },
                    new { name = "Topping", lines = new object[] { new { text = "syrup" } } },
                },
                stepGroups = new object[]
                {
                    new
                    {
                        name = "Mix",
                        steps = new[] { new { text = "Whisk." }, new { text = "Rest." } },
                    },
                },
            }
        );
        await Assert.That(created.StatusCode).IsEqualTo(HttpStatusCode.Created);
        return await created.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static string? Fraction(JsonElement line, string name) =>
        line.GetProperty(name) is { ValueKind: JsonValueKind.Object } fraction
            ? $"{fraction.GetProperty("numerator").GetInt64()}/{fraction.GetProperty("denominator").GetInt64()}"
            : null;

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
