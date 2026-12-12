using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Aspire.Hosting.Testing;
using KungFood.Integration.Tests.Households;
using KungFood.Integration.Tests.Passkeys;

namespace KungFood.Integration.Tests.Recipes;

public class WeekPlanOverTheApi
{
    private const string Monday = "2026-12-14";
    private const string Tuesday = "2026-12-15";
    private const string Friday = "2026-12-18";

    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task Meals_are_kept_in_order_moved_between_days_and_reordered()
    {
        using var browser = NewBrowser();
        await Register(browser, "Sam");
        var household = await HouseholdOf(browser);
        var bread = await MakeRecipe(browser, household, "Bread");
        var url = $"/api/households/{household}/week-plans/{Monday}";

        var empty = await (await browser.Get(url)).Content.ReadFromJsonAsync<JsonElement>();
        var added = await browser.Post(
            $"{url}/meals",
            new
            {
                day = Tuesday,
                kind = "Recipe",
                recipeId = bread,
                scale = new { numerator = 3, denominator = 2 },
                note = "for guests",
            }
        );
        var both = await browser.Post($"{url}/meals", new { day = Tuesday, kind = "EatingOut" });

        await Assert.That(empty.GetProperty("meals").GetArrayLength()).IsEqualTo(0);
        await Assert.That(added.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(both.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var reloaded = await (await browser.Get(url)).Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(reloaded.GetProperty("week").GetString()).IsEqualTo(Monday);
        var meals = Meals(reloaded);
        await Assert
            .That(meals.Select(m => m.GetProperty("kind").GetString()!))
            .IsEquivalentTo(new[] { "Recipe", "EatingOut" });
        await Assert
            .That(meals.Select(m => m.GetProperty("position").GetInt32()))
            .IsEquivalentTo(new[] { 0, 1 });
        var recipeMeal = meals[0];
        await Assert.That(recipeMeal.GetProperty("title").GetString()).IsEqualTo("Bread");
        await Assert.That(recipeMeal.GetProperty("recipeGone").GetBoolean()).IsFalse();
        await Assert.That(recipeMeal.GetProperty("note").GetString()).IsEqualTo("for guests");
        await Assert.That(recipeMeal.GetProperty("everyone").GetBoolean()).IsTrue();
        await Assert
            .That(recipeMeal.GetProperty("scale").GetProperty("numerator").GetInt64())
            .IsEqualTo(3L);
        await Assert
            .That(recipeMeal.GetProperty("scale").GetProperty("denominator").GetInt64())
            .IsEqualTo(2L);
        await Assert.That(recipeMeal.GetProperty("eaterIds").GetArrayLength()).IsEqualTo(1);
        var recipeMealId = recipeMeal.GetProperty("id").GetGuid();
        var outId = meals[1].GetProperty("id").GetGuid();

        var moved = await browser.Put(
            $"{url}/meals/{recipeMealId}/place",
            new { day = Friday, position = 0 }
        );
        await Assert.That(moved.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var afterMove = Meals(await moved.Content.ReadFromJsonAsync<JsonElement>());
        await Assert
            .That(
                afterMove
                    .Single(m => m.GetProperty("id").GetGuid() == recipeMealId)
                    .GetProperty("day")
                    .GetString()
            )
            .IsEqualTo(Friday);
        await Assert
            .That(
                afterMove
                    .Single(m => m.GetProperty("id").GetGuid() == outId)
                    .GetProperty("position")
                    .GetInt32()
            )
            .IsEqualTo(0);

        await browser.Put($"{url}/meals/{recipeMealId}/place", new { day = Tuesday, position = 1 });
        var reordered = await browser.Put(
            $"{url}/meals/{recipeMealId}/place",
            new { day = Tuesday, position = 0 }
        );
        var order = Meals(await (await browser.Get(url)).Content.ReadFromJsonAsync<JsonElement>());
        await Assert.That(reordered.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(order.Select(m => m.GetProperty("id").GetGuid()))
            .IsEquivalentTo(new[] { recipeMealId, outId });
        await Assert.That(order[0].GetProperty("id").GetGuid()).IsEqualTo(recipeMealId);
        await Assert.That(order[1].GetProperty("position").GetInt32()).IsEqualTo(1);

        var removed = await browser.Delete($"{url}/meals/{outId}");
        await Assert.That(removed.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(Meals(await removed.Content.ReadFromJsonAsync<JsonElement>()).Count)
            .IsEqualTo(1);
    }

    [Test]
    public async Task Another_household_reads_an_empty_week_and_gets_404_changing_the_first_ones_meal()
    {
        using var samsBrowser = NewBrowser();
        using var alexsBrowser = NewBrowser();
        await Register(samsBrowser, "Sam");
        await Register(alexsBrowser, "Alex");
        var sams = await HouseholdOf(samsBrowser);
        var alexs = await HouseholdOf(alexsBrowser);
        var samsUrl = $"/api/households/{sams}/week-plans/{Monday}";
        var alexsUrl = $"/api/households/{alexs}/week-plans/{Monday}";
        var planted = await samsBrowser.Post(
            $"{samsUrl}/meals",
            new { day = Tuesday, kind = "EatingOut" }
        );
        var meal = Meals(await planted.Content.ReadFromJsonAsync<JsonElement>())
            .Single()
            .GetProperty("id")
            .GetGuid();

        var responses = new[]
        {
            await alexsBrowser.Get(samsUrl),
            await alexsBrowser.Post($"{samsUrl}/meals", new { day = Tuesday, kind = "EatingOut" }),
            await alexsBrowser.Put($"{samsUrl}/meals/{meal}", new { note = "mine now" }),
            await alexsBrowser.Put(
                $"{samsUrl}/meals/{meal}/place",
                new { day = Friday, position = 0 }
            ),
            await alexsBrowser.Delete($"{samsUrl}/meals/{meal}"),
        };
        var own = await alexsBrowser.Get(alexsUrl);
        var asAlexOnHerOwn = await alexsBrowser.Put($"{alexsUrl}/meals/{meal}", new { });
        var stillThere = Meals(
            await (await samsBrowser.Get(samsUrl)).Content.ReadFromJsonAsync<JsonElement>()
        );

        await Assert.That(planted.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(responses.Select(r => r.StatusCode))
            .IsEquivalentTo(Enumerable.Repeat(HttpStatusCode.NotFound, 5));
        await Assert.That(own.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(Meals(await own.Content.ReadFromJsonAsync<JsonElement>())).IsEmpty();
        await Assert.That(asAlexOnHerOwn.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(stillThere.Count).IsEqualTo(1);
        await Assert.That(stillThere.Single().TryGetProperty("note", out _)).IsFalse();
    }

    [Test]
    public async Task A_planned_recipe_that_is_deleted_still_reads_with_its_title_and_the_next_planned_day_is_found()
    {
        using var browser = NewBrowser();
        await Register(browser, "Sam");
        var household = await HouseholdOf(browser);
        var pie = await MakeRecipe(browser, household, "Pie");
        var url = $"/api/households/{household}/week-plans/{Monday}";
        await browser.Post(
            $"{url}/meals",
            new
            {
                day = Friday,
                kind = "Recipe",
                recipeId = pie,
            }
        );
        await browser.Post(
            $"{url}/meals",
            new
            {
                day = Tuesday,
                kind = "Recipe",
                recipeId = pie,
            }
        );
        var planned = $"/api/households/{household}/recipes/{pie}/planned";

        var fromMonday = await (
            await browser.Get($"{planned}?from={Monday}")
        ).Content.ReadFromJsonAsync<JsonElement>();
        var fromWednesday = await (
            await browser.Get($"{planned}?from=2026-12-16")
        ).Content.ReadFromJsonAsync<JsonElement>();
        var afterAll = await (
            await browser.Get($"{planned}?from=2026-12-19")
        ).Content.ReadFromJsonAsync<JsonElement>();

        await Assert.That(fromMonday.GetProperty("on").GetString()).IsEqualTo(Tuesday);
        await Assert.That(fromWednesday.GetProperty("on").GetString()).IsEqualTo(Friday);
        await Assert.That(afterAll.GetProperty("on").ValueKind).IsEqualTo(JsonValueKind.Null);

        var deleted = await browser.Delete($"/api/households/{household}/recipes/{pie}");
        await Assert.That(deleted.IsSuccessStatusCode).IsTrue();

        var week = Meals(await (await browser.Get(url)).Content.ReadFromJsonAsync<JsonElement>());
        await Assert.That(week.Count).IsEqualTo(2);
        foreach (var meal in week)
        {
            await Assert.That(meal.GetProperty("recipeGone").GetBoolean()).IsTrue();
            await Assert.That(meal.GetProperty("title").GetString()).IsEqualTo("Pie");
        }
    }

    [Test]
    public async Task Leftovers_keep_their_link_and_the_raised_scale_and_go_with_their_meal()
    {
        using var browser = NewBrowser();
        await Register(browser, "Sam");
        var household = await HouseholdOf(browser);
        var dal = await MakeRecipe(browser, household, "Dal");
        var url = $"/api/households/{household}/week-plans/{Monday}";
        var planned = await browser.Post(
            $"{url}/meals",
            new
            {
                day = Tuesday,
                kind = "Recipe",
                recipeId = dal,
            }
        );
        var source = Meals(await planned.Content.ReadFromJsonAsync<JsonElement>())
            .Single()
            .GetProperty("id")
            .GetGuid();

        var first = await browser.Post(
            $"{url}/meals",
            new
            {
                day = Friday,
                kind = "Leftovers",
                leftoversOf = source,
                sourceScale = new { numerator = 2, denominator = 1 },
            }
        );
        var second = await browser.Post(
            $"{url}/meals",
            new
            {
                day = Friday,
                kind = "Leftovers",
                leftoversOf = source,
            }
        );
        var early = await browser.Post(
            $"{url}/meals",
            new
            {
                day = Monday,
                kind = "Leftovers",
                leftoversOf = source,
            }
        );

        await Assert.That(first.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(second.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(early.StatusCode).IsEqualTo(HttpStatusCode.Conflict);
        var reloaded = Meals(
            await (await browser.Get(url)).Content.ReadFromJsonAsync<JsonElement>()
        );
        var kept = reloaded.Single(m => m.GetProperty("id").GetGuid() == source);
        await Assert
            .That(kept.GetProperty("scale").GetProperty("numerator").GetInt64())
            .IsEqualTo(2L);
        await Assert.That(kept.GetProperty("leftoverIds").GetArrayLength()).IsEqualTo(2);
        var leftovers = reloaded
            .Where(m => m.GetProperty("kind").GetString() == "Leftovers")
            .ToList();
        await Assert.That(leftovers.Count).IsEqualTo(2);
        foreach (var meal in leftovers)
        {
            await Assert.That(meal.GetProperty("leftoversOf").GetGuid()).IsEqualTo(source);
            await Assert.That(meal.GetProperty("sourceDay").GetString()).IsEqualTo(Tuesday);
            await Assert.That(meal.GetProperty("title").GetString()).IsEqualTo("Dal");
            await Assert.That(meal.GetProperty("recipeId").GetGuid()).IsEqualTo(dal);
        }
        await Assert
            .That(leftovers.Select(m => m.GetProperty("position").GetInt32()))
            .IsEquivalentTo(new[] { 0, 1 });

        var late = await browser.Put(
            $"{url}/meals/{source}/place",
            new { day = Friday, position = 1 }
        );
        await Assert.That(late.StatusCode).IsEqualTo(HttpStatusCode.Conflict);

        var removed = await browser.Delete($"{url}/meals/{source}");
        await Assert.That(removed.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert
            .That(Meals(await (await browser.Get(url)).Content.ReadFromJsonAsync<JsonElement>()))
            .IsEmpty();
    }

    [Test]
    public async Task A_proposal_names_what_the_cook_log_says_and_accepting_it_adds_the_meals_in_one_change()
    {
        using var browser = NewBrowser();
        await Register(browser, "Sam");
        var household = await HouseholdOf(browser);
        var apple = await MakeRecipe(browser, household, "Apple pie");
        var bread = await MakeRecipe(browser, household, "Bread");
        var eaters = await (
            await browser.Get($"/api/households/{household}/eaters")
        ).Content.ReadFromJsonAsync<List<JsonElement>>();
        var sam = eaters!.Single().GetProperty("id").GetGuid();
        var cooked = await browser.Post(
            $"/api/households/{household}/recipes/{bread}/cook-log",
            new
            {
                cookedOn = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd"),
                verdicts = new[] { new { eaterId = sam, verdict = "Loved" } },
            }
        );
        var url = $"/api/households/{household}/week-plans/{Monday}";

        var proposed = await browser.Post(
            $"{url}/proposal",
            new
            {
                days = new[] { Tuesday },
                today = Monday,
                without = Array.Empty<Guid>(),
            }
        );

        await Assert.That(cooked.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(proposed.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var day = (await proposed.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("days")
            .EnumerateArray()
            .Single();
        await Assert
            .That(day.GetProperty("pick").GetProperty("recipeId").GetGuid())
            .IsEqualTo(apple);
        var alternate = day.GetProperty("alternates").EnumerateArray().Single();
        await Assert.That(alternate.GetProperty("recipeId").GetGuid()).IsEqualTo(bread);
        await Assert
            .That(
                alternate.GetProperty("reasons").EnumerateArray().Select(r => r.GetString()).First()
            )
            .IsEqualTo("Sam loved it");
        await Assert.That(Meals(await ReadWeek(browser, url))).IsEmpty();

        var accepted = await browser.Post(
            $"{url}/proposal/accepted",
            new
            {
                picks = new[]
                {
                    new { day = Tuesday, recipeId = apple },
                    new { day = Friday, recipeId = bread },
                },
            }
        );

        await Assert.That(accepted.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var meals = Meals(await ReadWeek(browser, url));
        await Assert.That(meals.Count).IsEqualTo(2);
        await Assert
            .That(meals.Select(m => m.GetProperty("title").GetString()!))
            .IsEquivalentTo(["Apple pie", "Bread"]);
        await Assert.That(meals.All(m => m.GetProperty("everyone").GetBoolean())).IsTrue();
    }

    [Test]
    public async Task A_recipe_with_a_food_an_eater_does_not_eat_is_named_on_its_page_and_left_out_of_the_proposal()
    {
        using var browser = NewBrowser();
        await Register(browser, "Sam");
        var household = await HouseholdOf(browser);
        var apple = await MakeRecipe(browser, household, "Apple pie");
        var satay = await MakeRecipe(browser, household, "Satay", "1/2 cup roasted peanuts");
        var sam = (
            await (
                await browser.Get($"/api/households/{household}/eaters")
            ).Content.ReadFromJsonAsync<List<JsonElement>>()
        )!
            .Single()
            .GetProperty("id")
            .GetGuid();
        var set = await browser.Put(
            $"/api/households/{household}/eaters/{sam}/foods",
            new { foods = new[] { new { food = "peanut", kind = "Allergy" } } }
        );
        var url = $"/api/households/{household}/week-plans/{Monday}";

        var read = await (
            await browser.Get($"/api/households/{household}/recipes/{satay}")
        ).Content.ReadFromJsonAsync<JsonElement>();
        var proposed = await browser.Post(
            $"{url}/proposal",
            new
            {
                days = new[] { Tuesday },
                today = Monday,
                without = Array.Empty<Guid>(),
            }
        );

        await Assert.That(set.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var conflict = read.GetProperty("foodConflicts").EnumerateArray().Single();
        await Assert.That(conflict.GetProperty("eaterName").GetString()).IsEqualTo("Sam");
        await Assert.That(conflict.GetProperty("food").GetString()).IsEqualTo("peanut");
        await Assert.That(conflict.GetProperty("kind").GetString()).IsEqualTo("Allergy");
        var body = await proposed.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(body.GetProperty("leftOut").GetInt32()).IsEqualTo(1);
        var day = body.GetProperty("days").EnumerateArray().Single();
        await Assert
            .That(day.GetProperty("pick").GetProperty("recipeId").GetGuid())
            .IsEqualTo(apple);
        await Assert.That(day.GetProperty("alternates").GetArrayLength()).IsEqualTo(0);
    }

    private static async Task<JsonElement> ReadWeek(Browser browser, string url) =>
        await (await browser.Get(url)).Content.ReadFromJsonAsync<JsonElement>();

    [Test]
    public async Task A_planned_meal_names_the_excluded_foods_of_its_eaters_and_only_theirs()
    {
        using var browser = NewBrowser();
        await Register(browser, "Sam");
        var household = await HouseholdOf(browser);
        var robin = (
            await (
                await browser.Post($"/api/households/{household}/eaters", new { name = "Robin" })
            ).Content.ReadFromJsonAsync<JsonElement>()
        )
            .GetProperty("id")
            .GetGuid();
        await browser.Put(
            $"/api/households/{household}/eaters/{robin}/foods",
            new { foods = new[] { new { food = "peanut", kind = "Allergy" } } }
        );
        var satay = await MakeRecipe(browser, household, "Satay", "1/2 cup peanuts");
        var plain = await MakeRecipe(browser, household, "Plain", "2 apples");
        var url = $"/api/households/{household}/week-plans/{Monday}";
        await browser.Post(
            $"{url}/meals",
            new
            {
                day = Tuesday,
                kind = "Recipe",
                recipeId = satay,
            }
        );
        await browser.Post(
            $"{url}/meals",
            new
            {
                day = Tuesday,
                kind = "Recipe",
                recipeId = plain,
            }
        );
        await browser.Post($"{url}/meals", new { day = Friday, kind = "EatingOut" });

        var week = await (await browser.Get(url)).Content.ReadFromJsonAsync<JsonElement>();

        await Assert.That(week.GetProperty("householdAvoidsFoods").GetBoolean()).IsTrue();
        var byTitle = Meals(week)
            .ToDictionary(m => m.TryGetProperty("title", out var t) ? t.GetString()! : "Out");
        var conflicts = byTitle["Satay"].GetProperty("foodConflicts").EnumerateArray().ToList();
        await Assert.That(conflicts.Count).IsEqualTo(1);
        await Assert.That(conflicts[0].GetProperty("eaterId").GetGuid()).IsEqualTo(robin);
        await Assert.That(conflicts[0].GetProperty("food").GetString()).IsEqualTo("peanut");
        await Assert.That(conflicts[0].GetProperty("kind").GetString()).IsEqualTo("Allergy");
        await Assert
            .That(byTitle["Plain"].GetProperty("foodConflicts").GetArrayLength())
            .IsEqualTo(0);
        await Assert
            .That(byTitle["Out"].GetProperty("foodConflicts").GetArrayLength())
            .IsEqualTo(0);
    }

    private static List<JsonElement> Meals(JsonElement week) =>
        [.. week.GetProperty("meals").EnumerateArray()];

    private static async Task<Guid> MakeRecipe(
        Browser browser,
        Guid household,
        string title,
        string line = "200 g flour"
    )
    {
        var created = await browser.Post(
            $"/api/households/{household}/recipes",
            new
            {
                title,
                ingredientGroups = new object[]
                {
                    new
                    {
                        name = (string?)null,
                        lines = new object[]
                        {
                            new
                            {
                                text = line,
                                quantity = new { numerator = 200, denominator = 1 },
                                unit = "g",
                                food = line == "200 g flour" ? "flour" : (string?)null,
                            },
                        },
                    },
                },
                stepGroups = new object[]
                {
                    new { name = (string?)null, steps = new[] { new { text = "Mix." } } },
                },
            }
        );
        await Assert.That(created.StatusCode).IsEqualTo(HttpStatusCode.Created);
        return (await created.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    private static async Task<Guid> HouseholdOf(Browser browser)
    {
        var response = await browser.Get("/api/households");
        return (await response.Content.ReadFromJsonAsync<List<HouseholdBody>>())!.Single().Id;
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
