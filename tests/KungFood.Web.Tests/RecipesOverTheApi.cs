using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentResults;
using KungFood.Application.Cookbooks;
using KungFood.Application.Recipes;
using KungFood.Domain.Foods;
using KungFood.Domain.Recipes;
using KungFood.Kitchen;
using KungFood.Testing;

namespace KungFood.Web.Tests;

/// <summary>
/// The recipe endpoints and nothing behind them: each answer a handler can give is stubbed at the bus (EdgeOnlySite). What a recipe does is
/// tested on Postgres, in KungFood.Integration.Tests/Recipes.
/// </summary>
public class RecipesOverTheApi
{
    private static readonly Guid Household = Guid.NewGuid();
    private static readonly Guid Sam = Guid.NewGuid();
    private static readonly Guid Stranger = Guid.NewGuid();
    private static readonly Guid RecipeId = Guid.NewGuid();
    private static readonly Guid Cookbook = Guid.NewGuid();
    private static readonly DateTimeOffset Day = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);
    private static readonly string Root = $"/api/households/{Household}/recipes";

    private static Recipe CreateBareRecipe() =>
        new(
            RecipeId,
            "Toast",
            [],
            [new StepGroup(Guid.NewGuid(), null, [new Step(Guid.NewGuid(), "Toast it.")])],
            Day,
            Day,
            1
        );

    [Test]
    public async Task The_list_is_a_200_of_each_recipe_with_its_tags_and_a_match_only_when_there_is_one()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var soup = Guid.NewGuid();
        site.Bus.WhenInvokedMessageOf<ListRecipes>(q =>
                q.Caller.HouseholdId == Household
                && q.Search == " lentil "
                && q.Tags!.SequenceEqual(new[] { "weeknight", "spicy" })
                && q.CookbookId == Cookbook
            )
            .RespondWith(
                Result.Ok<IReadOnlyList<RecipeListing>>([
                    new RecipeListing(
                        RecipeId,
                        "Stew",
                        Day,
                        Tags: ["weeknight", "spicy"],
                        PrepMinutes: 10,
                        CookMinutes: 30
                    ),
                    new RecipeListing(
                        soup,
                        "Soup",
                        Day,
                        Match: new RecipeMatch(RecipeMatchKind.Ingredient, "2 cups red lentils"),
                        Tags: []
                    ),
                    new RecipeListing(
                        Guid.NewGuid(),
                        "Barley",
                        Day,
                        Match: new RecipeMatch(RecipeMatchKind.Tag, "freezes well"),
                        Tags: ["freezes well"]
                    ),
                ])
            );

        var response = await site.CreateClient(Sam)
            .GetAsync($"{Root}?q=%20lentil%20&tag=weeknight&tag=spicy&cookbook={Cookbook}");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var items = (await response.Content.ReadFromJsonAsync<JsonElement>())
            .EnumerateArray()
            .ToList();
        var stew = items.First();
        var soupItem = items[1];
        var barley = items[2];
        await Assert.That(stew.GetProperty("id").GetGuid()).IsEqualTo(RecipeId);
        await Assert.That(stew.GetProperty("title").GetString()).IsEqualTo("Stew");
        await Assert
            .That(stew.GetProperty("tags").EnumerateArray().Select(t => t.GetString()!))
            .IsEquivalentTo(["weeknight", "spicy"]);
        await Assert.That(stew.TryGetProperty("match", out _)).IsFalse();
        await Assert.That(stew.GetProperty("totalMinutes").GetInt32()).IsEqualTo(40);
        await Assert.That(soupItem.TryGetProperty("totalMinutes", out _)).IsFalse();
        await Assert
            .That(soupItem.GetProperty("match").GetRawText())
            .IsEqualTo("""{"kind":"Ingredient","text":"2 cups red lentils"}""");
        await Assert.That(soupItem.GetProperty("tags").GetRawText()).IsEqualTo("[]");
        await Assert
            .That(barley.GetProperty("match").GetRawText())
            .IsEqualTo("""{"kind":"Tag","text":"freezes well"}""");
    }

    [Test]
    public async Task The_tags_are_a_200_of_label_and_count()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<ListRecipeTags>(q => q.Caller.HouseholdId == Household)
            .RespondWith<IReadOnlyList<RecipeTagCount>>([
                new RecipeTagCount("Vegetarian", 2),
                new RecipeTagCount("weeknight", 1),
            ]);

        var response = await site.CreateClient(Sam).GetAsync($"{Root}/tags");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(await response.Content.ReadAsStringAsync())
            .IsEqualTo("""[{"label":"Vegetarian","count":2},{"label":"weeknight","count":1}]""");
    }

    [Test]
    public async Task Renaming_a_tag_is_a_200_of_the_tag_as_it_is_now()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<RenameTag>(c =>
                c.Caller.HouseholdId == Household && c.From == "weeknight" && c.To == "Dinner"
            )
            .RespondWith(Result.Ok(new RecipeTagCount("Dinner", 3)));

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync($"{Root}/tags/rename", new { from = "weeknight", to = "Dinner" });

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(await response.Content.ReadAsStringAsync())
            .IsEqualTo("""{"label":"Dinner","count":3}""");
    }

    [Test]
    public async Task A_line_weighed_by_the_households_own_weight_says_household_and_is_no_estimate()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var line = new IngredientLine(
            Guid.NewGuid(),
            "1 cup sifted onion",
            Quantity.Exact(new Rational(1), Unit.Cup),
            "onion",
            null
        );
        var recipe = (
            CreateBareRecipe() with
            {
                IngredientGroups = [new IngredientGroup(Guid.NewGuid(), null, [line])],
            }
        )
            .WithKnownFoods(FoodSeed.BuildCatalogue())
            .WithHouseholdWeights([new HouseholdFoodWeight("onion", "cup", null, 150)]);
        site.Bus.WhenInvokedMessageOf<GetRecipe>().RespondWith(Result.Ok(recipe));

        var read = await site.CreateClient(Sam).GetFromJsonAsync<JsonElement>($"{Root}/{RecipeId}");

        await Assert
            .That(
                read.GetProperty("ingredientGroups")[0]
                    .GetProperty("lines")[0]
                    .GetProperty("weight")
                    .GetRawText()
            )
            .IsEqualTo(
                """{"grams":{"numerator":150,"denominator":1},"gramsTo":null,"source":"household","estimate":false,"basis":{"measure":"cup","preparation":null,"grams":{"numerator":150,"denominator":1}}}"""
            );
    }

    [Test]
    public async Task A_recipe_with_counted_lines_reads_with_its_nutrition_and_one_with_none_has_no_nutrition_field()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var salt = Guid.NewGuid();
        var recipe = (
            CreateBareRecipe() with
            {
                IngredientGroups =
                [
                    new IngredientGroup(
                        Guid.NewGuid(),
                        null,
                        [
                            new IngredientLine(
                                Guid.NewGuid(),
                                "200 g flour",
                                Quantity.Exact(new Rational(200), Unit.Gram),
                                "flour",
                                null
                            ),
                            new IngredientLine(
                                salt,
                                "salt to taste",
                                Quantity.ToTaste(),
                                "salt",
                                null
                            ),
                        ]
                    ),
                ],
                Yield = new RecipeYield(new Rational(4), null, "servings"),
            }
        ).WithKnownFoods(FoodSeed.BuildCatalogue());
        site.Bus.WhenInvokedMessageOf<GetRecipe>().RespondWith(Result.Ok(recipe));

        var read = await site.CreateClient(Sam).GetFromJsonAsync<JsonElement>($"{Root}/{RecipeId}");

        var nutrition = read.GetProperty("nutrition");
        await Assert.That(nutrition.GetProperty("basis").GetString()).IsEqualTo("serving");
        await Assert
            .That(nutrition.GetProperty("servings").GetRawText())
            .IsEqualTo("""{"numerator":4,"denominator":1}""");
        await Assert.That(nutrition.GetProperty("counted").GetInt32()).IsEqualTo(1);
        await Assert.That(nutrition.GetProperty("lines").GetInt32()).IsEqualTo(2);
        await Assert
            .That(nutrition.GetProperty("notCounted").GetRawText())
            .IsEqualTo($"""["{salt}"]""");
        await Assert
            .That(nutrition.GetProperty("nutrients")[0].GetRawText())
            .IsEqualTo(
                """{"key":"calories","amount":{"numerator":182,"denominator":1},"shown":"180","partial":false}"""
            );
        await Assert
            .That(
                nutrition
                    .GetProperty("nutrients")
                    .EnumerateArray()
                    .Select(n => n.GetProperty("key").GetString()!)
            )
            .IsEquivalentTo([
                "calories",
                "fat",
                "saturatedFat",
                "carbohydrate",
                "fiber",
                "sugars",
                "protein",
                "sodium",
            ]);

        using var other = EdgeOnlySite.CreateWithMember(Sam, Household);
        other.Bus.WhenInvokedMessageOf<GetRecipe>().RespondWith(Result.Ok(CreateBareRecipe()));
        var bare = await other
            .CreateClient(Sam)
            .GetFromJsonAsync<JsonElement>($"{Root}/{RecipeId}");
        await Assert.That(bare.TryGetProperty("nutrition", out _)).IsFalse();
    }

    [Test]
    public async Task Reading_a_recipe_is_a_200_with_its_lines_known_foods_weights_step_links_and_facts()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var eggs = Guid.NewGuid();
        var flour = Guid.NewGuid();
        var recipe = (
            new Recipe(
                RecipeId,
                "Pancakes",
                [
                    new IngredientGroup(
                        Guid.NewGuid(),
                        "Batter",
                        [
                            new IngredientLine(
                                flour,
                                "2 cups all-purpose flour",
                                Quantity.Exact(new Rational(2), Unit.Cup),
                                "all-purpose flour",
                                null
                            ),
                            new IngredientLine(eggs, "2 green onions", null, null, null),
                            new IngredientLine(
                                Guid.NewGuid(),
                                "2 tbsp dragon scales",
                                Quantity.Exact(new Rational(2), Unit.Tablespoon),
                                "dragon scales",
                                null
                            ),
                            new IngredientLine(
                                Guid.NewGuid(),
                                "1 tsp salt",
                                Quantity.Exact(new Rational(1), Unit.Teaspoon),
                                "salt",
                                null
                            ),
                        ]
                    ),
                ],
                [
                    new StepGroup(
                        Guid.NewGuid(),
                        null,
                        [
                            new Step(
                                Guid.NewGuid(),
                                "Whisk the eggs.",
                                [new IngredientLink(eggs, 10, 4)]
                            ),
                        ]
                    ),
                ],
                Day,
                Day,
                3
            ) with
            {
                Yield = new RecipeYield(new Rational(6), null, "servings"),
                PrepMinutes = 10,
                CookMinutes = 30,
                Notes = ["Better the next day."],
                Tags = ["breakfast"],
            }
        ).WithKnownFoods(FoodSeed.BuildCatalogue());
        site.Bus.WhenInvokedMessageOf<GetRecipe>(q =>
                q.Caller.HouseholdId == Household && q.RecipeId == RecipeId
            )
            .RespondWith(Result.Ok(recipe));

        var response = await site.CreateClient(Sam).GetAsync($"{Root}/{RecipeId}");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var read = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(read.GetProperty("version").GetInt32()).IsEqualTo(3);
        var lines = read.GetProperty("ingredientGroups")[0].GetProperty("lines");
        await Assert.That(lines[0].GetProperty("unit").GetString()).IsEqualTo("cup");
        await Assert.That(lines[0].GetProperty("food").GetString()).IsEqualTo("all-purpose flour");
        await Assert
            .That(lines[0].GetProperty("quantity").GetRawText())
            .IsEqualTo("""{"numerator":2,"denominator":1}""");
        await Assert
            .That(lines[0].GetProperty("knownFood").GetProperty("id").GetString())
            .IsEqualTo("flour");
        await Assert
            .That(lines[0].GetProperty("weight").GetRawText())
            .IsEqualTo(
                """{"grams":{"numerator":250,"denominator":1},"gramsTo":null,"source":"usda","estimate":true,"basis":{"measure":"cup","preparation":null,"grams":{"numerator":125,"denominator":1}}}"""
            );
        await Assert
            .That(lines[1].GetProperty("knownFood").GetRawText())
            .IsEqualTo(
                """{"id":"green-onion","name":"Green onion","category":"Vegetable","aisle":"Produce","scaleMode":"linear"}"""
            );
        await Assert
            .That(lines[3].GetProperty("knownFood").GetProperty("scaleMode").GetString())
            .IsEqualTo("sublinear");
        await Assert
            .That(lines[2].GetProperty("knownFood").ValueKind)
            .IsEqualTo(JsonValueKind.Null);
        await Assert.That(lines[2].GetProperty("weight").ValueKind).IsEqualTo(JsonValueKind.Null);
        await Assert
            .That(
                read.GetProperty("stepGroups")[0]
                    .GetProperty("steps")[0]
                    .GetProperty("links")
                    .GetRawText()
            )
            .IsEqualTo($$"""[{"lineId":"{{eggs}}","start":10,"length":4}]""");
        await Assert
            .That(read.GetProperty("yield").GetRawText())
            .IsEqualTo(
                """{"amount":{"numerator":6,"denominator":1},"amountTo":null,"unit":"servings"}"""
            );
        await Assert.That(read.GetProperty("prepMinutes").GetInt32()).IsEqualTo(10);
        await Assert.That(read.GetProperty("cookMinutes").GetInt32()).IsEqualTo(30);
        await Assert.That(read.TryGetProperty("totalMinutes", out _)).IsFalse();
        await Assert
            .That(read.GetProperty("notes")[0].GetString())
            .IsEqualTo("Better the next day.");
        await Assert.That(read.GetProperty("tags")[0].GetString()).IsEqualTo("breakfast");
    }

    [Test]
    public async Task A_recipe_with_no_facts_tags_or_links_leaves_those_members_off_the_wire_and_gives_each_step_an_empty_links_array()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<GetRecipe>().RespondWith(Result.Ok(CreateBareRecipe()));

        var response = await site.CreateClient(Sam).GetAsync($"{Root}/{RecipeId}");

        var written = await response.Content.ReadAsStringAsync();
        await Assert.That(written).DoesNotContain("\"yield\"");
        await Assert.That(written).DoesNotContain("Minutes");
        await Assert.That(written).DoesNotContain("\"notes\"");
        await Assert.That(written).DoesNotContain("\"tags\"");
        await Assert.That(written).Contains("\"links\":[]");
    }

    [Test]
    public async Task Creating_a_recipe_is_a_201_with_its_location_and_the_body_reaches_the_command_as_sent()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<CreateRecipe>(c =>
                c.Caller.HouseholdId == Household
                && c.Title == "Pancakes"
                && c.ImportId == null
                && c.IngredientGroups.Single().Lines.Single().Text == "2 eggs"
                && c.IngredientGroups.Single().Lines.Single().Ref == "eggs"
                && c.StepGroups.Single().Steps.Single().Links!.Single().LineRef == "eggs"
                && c.Facts!.Yield!.Unit == "servings"
                && c.Facts.PrepMinutes == 10
                && c.Facts.Notes!.Single() == "Warm."
                && c.Facts.Tags!.Single() == "breakfast"
            )
            .RespondWith(Result.Ok(CreateBareRecipe()));

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync(
                Root,
                new
                {
                    title = "Pancakes",
                    ingredientGroups = new[]
                    {
                        new { lines = new[] { new { text = "2 eggs", @ref = "eggs" } } },
                    },
                    stepGroups = new[]
                    {
                        new
                        {
                            steps = new[]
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
                    yield = new { unit = "servings" },
                    prepMinutes = 10,
                    notes = new[] { "Warm." },
                    tags = new[] { "breakfast" },
                }
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(response.Headers.Location!.AbsolutePath).IsEqualTo($"{Root}/{RecipeId}");
        await Assert
            .That(
                (await response.Content.ReadFromJsonAsync<JsonElement>())
                    .GetProperty("id")
                    .GetGuid()
            )
            .IsEqualTo(RecipeId);
    }

    [Test]
    public async Task Changing_a_recipe_is_a_200_of_the_recipe_as_changed_and_the_body_reaches_the_command_as_sent()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var line = Guid.NewGuid();
        site.Bus.WhenInvokedMessageOf<UpdateRecipe>(c =>
                c.Caller.HouseholdId == Household
                && c.RecipeId == RecipeId
                && c.Version == 2
                && c.Title == "Toast 2"
                && c.IngredientGroups.Single().Lines.Single().Id == line
            )
            .RespondWith(Result.Ok(CreateBareRecipe() with { Title = "Toast 2", Version = 3 }));

        var response = await site.CreateClient(Sam)
            .PutAsJsonAsync(
                $"{Root}/{RecipeId}",
                new
                {
                    version = 2,
                    title = "Toast 2",
                    ingredientGroups = new[]
                    {
                        new { lines = new[] { new { id = line, text = "bread" } } },
                    },
                }
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var read = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(read.GetProperty("title").GetString()).IsEqualTo("Toast 2");
        await Assert.That(read.GetProperty("version").GetInt32()).IsEqualTo(3);
    }

    [Test]
    public async Task A_line_that_uses_a_recipe_is_on_the_wire_as_its_id_and_title_and_one_that_does_not_has_null()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var dough = Guid.NewGuid();
        site.Bus.WhenInvokedMessageOf<GetRecipe>()
            .RespondWith(
                Result.Ok(
                    CreateBareRecipe() with
                    {
                        IngredientGroups =
                        [
                            new IngredientGroup(
                                Guid.NewGuid(),
                                null,
                                [
                                    new IngredientLine(
                                        Guid.NewGuid(),
                                        "2 cups pizza dough",
                                        Quantity.Exact(2, Unit.Cup),
                                        "pizza dough",
                                        null
                                    )
                                    {
                                        SubRecipeId = dough,
                                        SubRecipeTitle = "Pizza dough",
                                        SubRecipeYield = new RecipeYield(4, null, "cups"),
                                    },
                                    new IngredientLine(
                                        Guid.NewGuid(),
                                        "1 tsp salt",
                                        null,
                                        null,
                                        null
                                    ),
                                ]
                            ),
                        ],
                    }
                )
            );

        var response = await site.CreateClient(Sam).GetAsync($"{Root}/{RecipeId}");

        var lines = (await response.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("ingredientGroups")[0]
            .GetProperty("lines");
        var linked = lines[0].GetProperty("subRecipe");
        await Assert.That(linked.GetProperty("id").GetGuid()).IsEqualTo(dough);
        await Assert.That(linked.GetProperty("title").GetString()).IsEqualTo("Pizza dough");
        await Assert
            .That(linked.GetProperty("scale").GetProperty("numerator").GetInt64())
            .IsEqualTo(1);
        await Assert
            .That(linked.GetProperty("scale").GetProperty("denominator").GetInt64())
            .IsEqualTo(2);
        await Assert
            .That(lines[1].GetProperty("subRecipe").ValueKind)
            .IsEqualTo(JsonValueKind.Null);
    }

    [Test]
    public async Task The_recipe_a_line_uses_reaches_the_command_as_sent_when_creating_and_when_changing()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var dough = Guid.NewGuid();
        var line = Guid.NewGuid();
        site.Bus.WhenInvokedMessageOf<CreateRecipe>(c =>
                c.IngredientGroups.Single().Lines.Single().SubRecipeId == dough
            )
            .RespondWith(Result.Ok(CreateBareRecipe()));
        site.Bus.WhenInvokedMessageOf<UpdateRecipe>(c =>
                c.IngredientGroups.Single().Lines.Single().Id == line
                && c.IngredientGroups.Single().Lines.Single().SubRecipeId == dough
            )
            .RespondWith(Result.Ok(CreateBareRecipe()));

        var created = await site.CreateClient(Sam)
            .PostAsJsonAsync(
                Root,
                new
                {
                    title = "Pizza",
                    ingredientGroups = new[]
                    {
                        new
                        {
                            lines = new[]
                            {
                                new { text = "1 batch pizza dough", subRecipeId = dough },
                            },
                        },
                    },
                }
            );
        var changed = await site.CreateClient(Sam)
            .PutAsJsonAsync(
                $"{Root}/{RecipeId}",
                new
                {
                    version = 1,
                    title = "Pizza",
                    ingredientGroups = new[]
                    {
                        new
                        {
                            lines = new[]
                            {
                                new
                                {
                                    id = line,
                                    text = "1 batch pizza dough",
                                    subRecipeId = dough,
                                },
                            },
                        },
                    },
                }
            );

        await Assert.That(created.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(changed.StatusCode).IsEqualTo(HttpStatusCode.OK);
    }

    [Test]
    [Arguments(
        "is not a recipe of this household",
        "The linked recipe is not a recipe of this household."
    )]
    [Arguments("cannot be this recipe", "A recipe cannot use itself.")]
    [Arguments("already uses this recipe", "That recipe already uses this one.")]
    public async Task A_refused_recipe_link_is_a_400_that_says_so_at_the_line(
        string reason,
        string detail
    )
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        const string field = "ingredientGroups[0].lines[1].subRecipeId";
        site.Bus.WhenInvokedMessageOf<UpdateRecipe>()
            .RespondWith(Result.Fail<Recipe>(new RecipeInvalid(field, reason)));

        var response = await site.CreateClient(Sam)
            .PutAsJsonAsync($"{Root}/{RecipeId}", new { version = 1, title = "Pizza" });

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(problem.GetProperty("field").GetString()).IsEqualTo(field);
        await Assert.That(problem.GetProperty("detail").GetString()).IsEqualTo(detail);
    }

    [Test]
    public async Task The_versions_are_a_200_of_who_saved_each_and_when()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<ListRecipeVersions>(q => q.RecipeId == RecipeId)
            .RespondWith(
                Result.Ok<IReadOnlyList<RecipeVersionListing>>([
                    new RecipeVersionListing(2, Sam, "Sam", Day),
                    new RecipeVersionListing(1, Sam, null, Day),
                ])
            );

        var response = await site.CreateClient(Sam).GetAsync($"{Root}/{RecipeId}/versions");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var versions = (await response.Content.ReadFromJsonAsync<JsonElement>()).EnumerateArray();
        await Assert
            .That(versions.Select(v => v.GetProperty("version").GetInt32()))
            .IsEquivalentTo([2, 1]);
        await Assert.That(versions.First().GetProperty("savedBy").GetGuid()).IsEqualTo(Sam);
        await Assert.That(versions.First().GetProperty("savedByName").GetString()).IsEqualTo("Sam");
    }

    [Test]
    public async Task The_changes_between_two_versions_are_a_200_told_with_their_own_kinds()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<CompareRecipeVersions>(q =>
                q.RecipeId == RecipeId && q.From == 1 && q.To == 3
            )
            .RespondWith(
                Result.Ok<IReadOnlyList<RecipeChange>>([
                    new TitleChanged("Toast", "Toast 2"),
                    new TagAdded("weeknight"),
                    new YieldChanged(
                        new RecipeYield(new Rational(4), null, "servings"),
                        new RecipeYield(new Rational(6), null, "servings")
                    ),
                    new TimeChanged(RecipeTime.Cook, 20, 30),
                    new NoteChanged("Old tip.", "New tip."),
                    new RecipePartsReordered(RecipePart.Notes, null, null),
                ])
            );

        var response = await site.CreateClient(Sam)
            .GetAsync($"{Root}/{RecipeId}/versions/3/changes?since=1");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var changes = (await response.Content.ReadFromJsonAsync<JsonElement>())
            .EnumerateArray()
            .ToList();
        await Assert
            .That(changes.Select(c => c.GetProperty("kind").GetString()!))
            .IsEquivalentTo([
                "TitleChanged",
                "TagAdded",
                "YieldChanged",
                "CookTimeChanged",
                "NoteChanged",
                "PartsReordered",
            ]);
        await Assert.That(changes[1].GetProperty("tag").GetString()).IsEqualTo("weeknight");
        await Assert
            .That(changes[2].GetProperty("yield").GetRawText())
            .IsEqualTo(
                """{"amount":{"numerator":6,"denominator":1},"amountTo":null,"unit":"servings"}"""
            );
        await Assert
            .That(
                changes[2]
                    .GetProperty("previousYield")
                    .GetProperty("amount")
                    .GetProperty("numerator")
                    .GetInt64()
            )
            .IsEqualTo(4);
        await Assert.That(changes[3].GetProperty("minutes").GetInt32()).IsEqualTo(30);
        await Assert.That(changes[3].GetProperty("previousMinutes").GetInt32()).IsEqualTo(20);
        await Assert.That(changes[4].GetProperty("note").GetString()).IsEqualTo("New tip.");
        await Assert.That(changes[4].GetProperty("previousNote").GetString()).IsEqualTo("Old tip.");
        await Assert.That(changes[5].GetProperty("part").GetString()).IsEqualTo("Notes");
    }

    [Test]
    public async Task Asking_for_changes_without_saying_since_when_is_a_400()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);

        var response = await site.CreateClient(Sam)
            .GetAsync($"{Root}/{RecipeId}/versions/3/changes");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(site.Bus.Invoked.Count).IsEqualTo(1);
    }

    [Test]
    public async Task Restoring_a_version_is_a_200_of_the_recipe_and_the_version_expected_reaches_the_command()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<RestoreRecipeVersion>(c =>
                c.RecipeId == RecipeId && c.Version == 1 && c.ExpectedVersion == 2
            )
            .RespondWith(Result.Ok(CreateBareRecipe() with { Version = 3 }));

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync($"{Root}/{RecipeId}/versions/1/restore", new { version = 2 });

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(
                (await response.Content.ReadFromJsonAsync<JsonElement>())
                    .GetProperty("version")
                    .GetInt32()
            )
            .IsEqualTo(3);
    }

    [Test]
    public async Task A_yield_in_words_only_is_on_the_wire_without_an_amount()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<GetRecipe>()
            .RespondWith(
                Result.Ok(
                    CreateBareRecipe() with
                    {
                        Yield = new RecipeYield(null, null, "one 9-inch pie"),
                    }
                )
            );

        var response = await site.CreateClient(Sam).GetAsync($"{Root}/{RecipeId}");

        var read = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert
            .That(read.GetProperty("yield").GetRawText())
            .IsEqualTo("""{"amount":null,"amountTo":null,"unit":"one 9-inch pie"}""");
    }

    [Test]
    public async Task A_household_with_no_recipes_gets_a_200_of_an_empty_list()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<ListRecipes>()
            .RespondWith(Result.Ok<IReadOnlyList<RecipeListing>>([]));

        var response = await site.CreateClient(Sam).GetAsync(Root);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(await response.Content.ReadAsStringAsync()).IsEqualTo("[]");
    }

    [Test]
    public async Task Deleting_a_recipe_is_a_204_with_no_body()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<DeleteRecipe>(c =>
                c.Caller.HouseholdId == Household && c.RecipeId == RecipeId
            )
            .RespondWith(Result.Ok());

        var response = await site.CreateClient(Sam).DeleteAsync($"{Root}/{RecipeId}");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(await response.Content.ReadAsStringAsync()).IsEmpty();
    }

    [Test]
    [Arguments("ListRecipes", "recipe-search-too-long", 400, null, null)]
    [Arguments("ListRecipes", "recipe-tag-filter-too-many", 400, null, null)]
    [Arguments("ListRecipes", "no-such-cookbook", 404, null, null)]
    [Arguments("RenameRecipeTag", "tag-name-invalid", 400, null, "blank")]
    [Arguments("RenameRecipeTag", "tag-name-invalid", 400, null, "has-comma")]
    [Arguments("RenameRecipeTag", "no-such-tag", 404, null, null)]
    [Arguments("RenameRecipeTag", "recipe-changed", 409, null, null)]
    [Arguments("GetRecipe", "no-such-recipe", 404, null, null)]
    [Arguments("CreateRecipe", "recipe-invalid", 400, "title", null)]
    [Arguments("CreateRecipe", "recipe-tag-invalid", 400, "tags[1]", "too-long")]
    [Arguments("CreateRecipe", "recipe-tag-invalid", 400, "tags", "too-many")]
    [Arguments("CreateRecipe", "recipe-tag-invalid", 400, "tags[0]", "has-comma")]
    [Arguments("CreateRecipe", "recipe-tag-invalid", 400, "tags[0]", "has-control-character")]
    [Arguments("CreateRecipe", "recipe-tag-invalid", 400, "tags[2]", "duplicate")]
    [Arguments("UpdateRecipe", "recipe-invalid", 400, "version", null)]
    [Arguments("UpdateRecipe", "recipe-tag-invalid", 400, "tags[0]", "has-comma")]
    [Arguments("UpdateRecipe", "no-such-recipe", 404, null, null)]
    [Arguments("UpdateRecipe", "recipe-changed", 409, null, null)]
    [Arguments("ListRecipeVersions", "no-such-recipe", 404, null, null)]
    [Arguments("ListRecipeVersionChanges", "no-such-recipe", 404, null, null)]
    [Arguments("ListRecipeVersionChanges", "no-such-recipe-version", 404, null, null)]
    [Arguments("RestoreRecipeVersion", "no-such-recipe", 404, null, null)]
    [Arguments("RestoreRecipeVersion", "no-such-recipe-version", 404, null, null)]
    [Arguments("RestoreRecipeVersion", "recipe-invalid", 400, "version", null)]
    [Arguments("RestoreRecipeVersion", "recipe-changed", 409, null, null)]
    [Arguments("DeleteRecipe", "no-such-recipe", 404, null, null)]
    public async Task Each_refusal_is_its_problem_with_its_status_and_what_names_the_fault(
        string endpoint,
        string slug,
        int status,
        string? field,
        string? reason
    )
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        Answer(site, endpoint, CreateRefusal(slug, field, reason));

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
            .That(problem.TryGetProperty("field", out var named) ? named.GetString() : null)
            .IsEqualTo(field);
        if (field is not null)
            await Assert.That(problem.GetProperty("detail").GetString()).Contains(field);
        await Assert
            .That(problem.TryGetProperty("reason", out var given) ? given.GetString() : null)
            .IsEqualTo(reason);
    }

    [Test]
    [MethodDataSource(nameof(ListEndpoints))]
    public async Task Every_recipe_endpoint_refuses_a_signed_out_request(string endpoint)
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);

        var response = await site.CreateClient().SendAsync(BuildRequest(endpoint));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(site.Bus.Invoked).IsEmpty();
    }

    [Test]
    [MethodDataSource(nameof(ListEndpoints))]
    public async Task Every_recipe_endpoint_answers_an_account_that_is_not_a_member_as_no_such_household_and_asks_nothing_of_the_recipes(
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
            "ListRecipes",
            "ListRecipeTags",
            "RenameRecipeTag",
            "GetRecipe",
            "CreateRecipe",
            "UpdateRecipe",
            "ListRecipeVersions",
            "ListRecipeVersionChanges",
            "RestoreRecipeVersion",
            "DeleteRecipe",
        ];

    private static HttpRequestMessage BuildRequest(string endpoint)
    {
        var recipe = $"{Root}/{RecipeId}";
        var (method, path, body) = endpoint switch
        {
            "ListRecipes" => (HttpMethod.Get, Root, null),
            "ListRecipeTags" => (HttpMethod.Get, $"{Root}/tags", null),
            "RenameRecipeTag" => (
                HttpMethod.Post,
                $"{Root}/tags/rename",
                new { from = "a", to = "b" }
            ),
            "GetRecipe" => (HttpMethod.Get, recipe, null),
            "CreateRecipe" => (HttpMethod.Post, Root, (object?)new { title = "x" }),
            "UpdateRecipe" => (HttpMethod.Put, recipe, new { version = 1, title = "x" }),
            "ListRecipeVersions" => (HttpMethod.Get, $"{recipe}/versions", null),
            "ListRecipeVersionChanges" => (
                HttpMethod.Get,
                $"{recipe}/versions/2/changes?since=1",
                null
            ),
            "RestoreRecipeVersion" => (
                HttpMethod.Post,
                $"{recipe}/versions/1/restore",
                new { version = 2 }
            ),
            "DeleteRecipe" => (HttpMethod.Delete, recipe, null),
            _ => throw new ArgumentOutOfRangeException(nameof(endpoint)),
        };
        return new HttpRequestMessage(method, path)
        {
            Content = body is null ? null : JsonContent.Create(body),
        };
    }

    /// <summary>The refusal the endpoint's message gets, whatever the message's result type.</summary>
    private static void Answer(EdgeOnlySite site, string endpoint, IError refusal)
    {
        switch (endpoint)
        {
            case "ListRecipes":
                site.Bus.WhenInvokedMessageOf<ListRecipes>()
                    .RespondWith(Result.Fail<IReadOnlyList<RecipeListing>>(refusal));
                break;
            case "RenameRecipeTag":
                site.Bus.WhenInvokedMessageOf<RenameTag>()
                    .RespondWith(Result.Fail<RecipeTagCount>(refusal));
                break;
            case "GetRecipe":
                site.Bus.WhenInvokedMessageOf<GetRecipe>()
                    .RespondWith(Result.Fail<Recipe>(refusal));
                break;
            case "CreateRecipe":
                site.Bus.WhenInvokedMessageOf<CreateRecipe>()
                    .RespondWith(Result.Fail<Recipe>(refusal));
                break;
            case "UpdateRecipe":
                site.Bus.WhenInvokedMessageOf<UpdateRecipe>()
                    .RespondWith(Result.Fail<Recipe>(refusal));
                break;
            case "ListRecipeVersions":
                site.Bus.WhenInvokedMessageOf<ListRecipeVersions>()
                    .RespondWith(Result.Fail<IReadOnlyList<RecipeVersionListing>>(refusal));
                break;
            case "ListRecipeVersionChanges":
                site.Bus.WhenInvokedMessageOf<CompareRecipeVersions>()
                    .RespondWith(Result.Fail<IReadOnlyList<RecipeChange>>(refusal));
                break;
            case "RestoreRecipeVersion":
                site.Bus.WhenInvokedMessageOf<RestoreRecipeVersion>()
                    .RespondWith(Result.Fail<Recipe>(refusal));
                break;
            case "DeleteRecipe":
                site.Bus.WhenInvokedMessageOf<DeleteRecipe>().RespondWith(Result.Fail(refusal));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(endpoint));
        }
    }

    private static IError CreateRefusal(string slug, string? field, string? reason) =>
        slug switch
        {
            "no-such-recipe" => new NoSuchRecipe(),
            "no-such-recipe-version" => new NoSuchRecipeVersion(),
            "recipe-changed" => new RecipeVersionConflict(),
            "recipe-search-too-long" => new SearchTooLong(),
            "recipe-tag-filter-too-many" => new TooManyTagFilters(),
            "no-such-cookbook" => new NoSuchCookbook(),
            "no-such-tag" => new NoSuchTag(),
            "tag-name-invalid" => new TagNameInvalid(
                reason == "blank" ? TagProblem.Blank : TagProblem.HasComma
            ),
            "recipe-invalid" => new RecipeInvalid(field!, "is not valid"),
            "recipe-tag-invalid" => new RecipeTagInvalid(
                field!,
                reason switch
                {
                    "too-long" => TagProblem.TooLong,
                    "too-many" => TagProblem.TooMany,
                    "has-comma" => TagProblem.HasComma,
                    "has-control-character" => TagProblem.HasControlCharacter,
                    _ => TagProblem.Duplicate,
                }
            ),
            _ => throw new ArgumentOutOfRangeException(nameof(slug)),
        };
}
