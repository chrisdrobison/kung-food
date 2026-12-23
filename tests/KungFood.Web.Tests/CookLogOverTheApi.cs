using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentResults;
using KungFood.Application.CookLog;
using KungFood.Application.Planning;
using KungFood.Application.Recipes;
using KungFood.Domain.CookLog;
using KungFood.Domain.Planning;
using KungFood.Domain.Recipes;
using KungFood.Kitchen;

namespace KungFood.Web.Tests;

/// <summary>
/// The cook log endpoints and nothing behind them: each answer a handler can give is stubbed at the bus (EdgeOnlySite). What the log does
/// is tested on Postgres, in KungFood.Integration.Tests/CookLog.
/// </summary>
public class CookLogOverTheApi
{
    private static readonly Guid Household = Guid.NewGuid();
    private static readonly Guid Sam = Guid.NewGuid();
    private static readonly Guid Stranger = Guid.NewGuid();
    private static readonly Guid RecipeId = Guid.NewGuid();
    private static readonly Guid EntryId = Guid.NewGuid();
    private static readonly Guid Robin = Guid.NewGuid();
    private static readonly Guid MealId = Guid.NewGuid();
    private static readonly DateOnly Cooked = new(2026, 12, 5);
    private static readonly DateOnly Monday = new(2026, 12, 7);
    private static readonly DateTimeOffset Day = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);
    private static readonly string Root =
        $"/api/households/{Household}/recipes/{RecipeId}/cook-log";

    private static readonly CookLogEntry Entry = new(
        EntryId,
        RecipeId,
        Cooked,
        new Rational(3, 2),
        "Good",
        Sam,
        Day,
        [
            new EaterVerdict(Robin, "Robin", Verdict.Refused, "Too spicy"),
            new EaterVerdict(Sam, "Sam", Verdict.Loved, null),
        ]
    );

    [Test]
    public async Task The_list_is_a_200_of_the_entries_in_the_order_given_with_a_note_only_when_there_is_one()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var bare = Entry with { Id = Guid.NewGuid(), Note = null, Verdicts = [] };
        site.Bus.WhenInvokedMessageOf<ListCookLog>(q =>
                q.Caller.HouseholdId == Household && q.RecipeId == RecipeId
            )
            .RespondWith(Result.Ok<IReadOnlyList<CookLogEntry>>([Entry, bare]));

        var response = await site.CreateClient(Sam).GetAsync(Root);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var entries = (await response.Content.ReadFromJsonAsync<JsonElement>())
            .EnumerateArray()
            .ToList();
        await Assert
            .That(entries.Select(e => e.GetProperty("id").GetGuid()))
            .IsEquivalentTo([EntryId, bare.Id], TUnit.Assertions.Enums.CollectionOrdering.Matching);
        var first = entries[0];
        await Assert
            .That(first.EnumerateObject().Select(p => p.Name))
            .IsEquivalentTo([
                "id",
                "cookedOn",
                "scale",
                "recordedBy",
                "recordedAt",
                "verdicts",
                "note",
            ]);
        await Assert.That(first.GetProperty("cookedOn").GetString()).IsEqualTo("2026-12-05");
        await Assert
            .That(first.GetProperty("scale").GetRawText())
            .IsEqualTo("""{"numerator":3,"denominator":2}""");
        await Assert.That(first.GetProperty("recordedBy").GetGuid()).IsEqualTo(Sam);
        await Assert.That(first.GetProperty("recordedAt").GetDateTimeOffset()).IsEqualTo(Day);
        await Assert.That(first.GetProperty("note").GetString()).IsEqualTo("Good");
        await Assert
            .That(first.GetProperty("verdicts")[0].GetRawText())
            .IsEqualTo(
                $$"""{"eaterId":"{{Robin}}","eaterName":"Robin","verdict":"Refused","note":"Too spicy"}"""
            );
        await Assert
            .That(first.GetProperty("verdicts")[1].GetRawText())
            .IsEqualTo($$"""{"eaterId":"{{Sam}}","eaterName":"Sam","verdict":"Loved"}""");
        await Assert.That(entries[1].TryGetProperty("note", out _)).IsFalse();
        await Assert.That(entries[1].GetProperty("verdicts").GetRawText()).IsEqualTo("[]");
    }

    [Test]
    public async Task Recording_a_cook_sends_the_date_scale_note_verdicts_and_planned_meal_on_and_is_a_201_with_its_location()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<RecordCookLogEntry>(c =>
                c.Caller.HouseholdId == Household
                && c.RecipeId == RecipeId
                && c.Entry.CookedOn == Cooked
                && c.Entry.ScaleNumerator == 3
                && c.Entry.ScaleDenominator == 2
                && c.Entry.Note == " Good "
                && c.Entry.Verdicts.Count == 2
                && c.Entry.Verdicts[0]
                    == new CookLogVerdictInput(Robin, Verdict.Refused, "Too spicy")
                && c.Entry.Verdicts[1] == new CookLogVerdictInput(Sam, Verdict.Loved, null)
                && c.PlannedMeal == new PlannedMealReference(Monday, MealId)
            )
            .RespondWith(Result.Ok(Entry));

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync(
                Root,
                new
                {
                    cookedOn = "2026-12-05",
                    scale = new { numerator = 3, denominator = 2 },
                    note = " Good ",
                    verdicts = new object[]
                    {
                        new
                        {
                            eaterId = Robin,
                            verdict = "Refused",
                            note = "Too spicy",
                        },
                        new { eaterId = Sam, verdict = "Loved" },
                    },
                    plannedMeal = new { week = "2026-12-07", mealId = MealId },
                }
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Created);
        await Assert.That(response.Headers.Location!.AbsolutePath).IsEqualTo(Root);
        var entry = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(entry.GetProperty("id").GetGuid()).IsEqualTo(EntryId);
    }

    [Test]
    public async Task A_body_without_a_date_is_sent_on_with_no_date_for_the_rules_to_refuse()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<RecordCookLogEntry>(c =>
                c.Entry.CookedOn is null
                && c.Entry.ScaleNumerator is null
                && c.Entry.Verdicts.Count == 0
                && c.PlannedMeal is null
            )
            .RespondWith(
                Result.Fail<CookLogEntry>(new CookLogDateInvalid(CookLogDateProblem.Missing))
            );

        var response = await site.CreateClient(Sam).PostAsJsonAsync(Root, new { });

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
    }

    [Test]
    public async Task A_verdict_that_is_not_one_of_the_four_is_a_400_and_asks_nothing_of_the_log()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);

        var response = await site.CreateClient(Sam)
            .PostAsJsonAsync(
                Root,
                new
                {
                    cookedOn = "2026-12-05",
                    verdicts = new[] { new { eaterId = Robin, verdict = "Adored" } },
                }
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert.That(site.Bus.Invoked.Count).IsEqualTo(1);
    }

    [Test]
    public async Task Changing_an_entry_sends_what_it_becomes_on_and_is_a_200_of_the_entry_as_changed()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<UpdateCookLogEntry>(c =>
                c.Caller.HouseholdId == Household
                && c.RecipeId == RecipeId
                && c.EntryId == EntryId
                && c.Entry.CookedOn == Cooked
                && c.Entry.Note == "Edited"
                && c.Entry.Verdicts.SequenceEqual(
                    new[] { new CookLogVerdictInput(Robin, Verdict.Liked, null) }
                )
            )
            .RespondWith(Result.Ok(Entry with { Note = "Edited" }));

        var response = await site.CreateClient(Sam)
            .PutAsJsonAsync(
                $"{Root}/{EntryId}",
                new
                {
                    cookedOn = "2026-12-05",
                    note = "Edited",
                    verdicts = new[] { new { eaterId = Robin, verdict = "Liked" } },
                }
            );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        var changed = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(changed.GetProperty("note").GetString()).IsEqualTo("Edited");
    }

    [Test]
    public async Task Deleting_an_entry_is_a_204_with_no_body()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        Answer(site, "Delete", null);

        var response = await site.CreateClient(Sam).SendAsync(BuildRequest("Delete"));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
        await Assert.That(await response.Content.ReadAsStringAsync()).IsEmpty();
    }

    [Test]
    public async Task A_future_date_is_a_400_with_a_plain_reason()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        Answer(site, "Record", new CookLogDateInvalid(CookLogDateProblem.Future));

        var response = await site.CreateClient(Sam).SendAsync(BuildRequest("Record"));

        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert
            .That(problem.GetProperty("detail").GetString())
            .IsEqualTo("A recipe cannot have been cooked in the future.");
    }

    [Test]
    public async Task The_recipe_read_carries_the_cook_log_summary_and_a_recipe_never_cooked_has_no_cook_log_member()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        var cooked = new Recipe(RecipeId, "Chili", [], [], Day, Day, 1)
        {
            CookLog = CookLogRules.Summarise([Entry]),
        };
        site.Bus.WhenInvokedMessageOf<GetRecipe>(q => q.RecipeId == RecipeId)
            .RespondWith(Result.Ok(cooked));
        site.Bus.WhenInvokedMessageOf<GetRecipe>(q => q.RecipeId != RecipeId)
            .RespondWith(Result.Ok(cooked with { CookLog = null }));

        var read = await site.CreateClient(Sam)
            .GetAsync($"/api/households/{Household}/recipes/{RecipeId}");
        var never = await site.CreateClient(Sam)
            .GetAsync($"/api/households/{Household}/recipes/{Guid.NewGuid()}");

        var summary = (await read.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("cookLog");
        await Assert.That(summary.GetProperty("lastCookedOn").GetString()).IsEqualTo("2026-12-05");
        await Assert.That(summary.GetProperty("timesCooked").GetInt32()).IsEqualTo(1);
        await Assert
            .That(summary.GetProperty("verdicts")[0].GetRawText())
            .IsEqualTo(
                $$"""{"eaterId":"{{Robin}}","eaterName":"Robin","verdict":"Refused","cookedOn":"2026-12-05","note":"Too spicy"}"""
            );
        await Assert
            .That(summary.GetProperty("lastNote").GetRawText())
            .IsEqualTo("""{"text":"Good","cookedOn":"2026-12-05"}""");
        await Assert.That((await never.Content.ReadAsStringAsync())).DoesNotContain("cookLog");
    }

    [Test]
    public async Task The_recipe_list_carries_the_cook_log_and_cookbooks_only_for_a_recipe_that_has_them()
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);
        site.Bus.WhenInvokedMessageOf<ListRecipes>()
            .RespondWith(
                Result.Ok<IReadOnlyList<RecipeListing>>([
                    new RecipeListing(
                        RecipeId,
                        "Chili",
                        Day,
                        LastCookedOn: Cooked,
                        Verdicts: [new ListedVerdict(Robin, "Robin", Verdict.Refused, Cooked)],
                        CookbookIds: [Household]
                    ),
                    new RecipeListing(Guid.NewGuid(), "Soup", Day),
                ])
            );

        var response = await site.CreateClient(Sam)
            .GetAsync($"/api/households/{Household}/recipes");

        var items = (await response.Content.ReadFromJsonAsync<JsonElement>())
            .EnumerateArray()
            .ToList();
        await Assert.That(items[0].GetProperty("lastCookedOn").GetString()).IsEqualTo("2026-12-05");
        await Assert.That(items[1].TryGetProperty("lastCookedOn", out _)).IsFalse();
        await Assert
            .That(items[0].GetProperty("verdicts").GetRawText())
            .IsEqualTo(
                $$"""[{"eaterId":"{{Robin}}","eaterName":"Robin","verdict":"Refused","cookedOn":"2026-12-05"}]"""
            );
        await Assert
            .That(items[0].GetProperty("cookbookIds").GetRawText())
            .IsEqualTo($$"""["{{Household}}"]""");
        await Assert.That(items[1].TryGetProperty("verdicts", out _)).IsFalse();
        await Assert.That(items[1].TryGetProperty("cookbookIds", out _)).IsFalse();
    }

    [Test]
    [Arguments("List", "no-such-recipe", 404, null)]
    [Arguments("Record", "cook-log-date-invalid", 400, "missing")]
    [Arguments("Record", "cook-log-date-invalid", 400, "future")]
    [Arguments("Record", "cook-log-date-invalid", 400, "too-old")]
    [Arguments("Record", "cook-log-scale-invalid", 400, null)]
    [Arguments("Record", "cook-log-note-too-long", 400, null)]
    [Arguments("Record", "cook-log-verdict-invalid", 400, "unknown-eater")]
    [Arguments("Record", "cook-log-verdict-invalid", 400, "repeated-eater")]
    [Arguments("Record", "no-such-recipe", 404, null)]
    [Arguments("Record", "week-invalid", 400, "not-monday")]
    [Arguments("Record", "week-invalid", 400, "out-of-range")]
    [Arguments("Record", "no-such-planned-meal", 404, null)]
    [Arguments("Record", "planned-meal-not-a-recipe-meal", 409, null)]
    [Arguments("Record", "planned-meal-other-recipe", 409, null)]
    [Arguments("Record", "planned-meal-already-recorded", 409, null)]
    [Arguments("Change", "cook-log-date-invalid", 400, "future")]
    [Arguments("Change", "no-such-cook-log-entry", 404, null)]
    [Arguments("Change", "no-such-recipe", 404, null)]
    [Arguments("Delete", "no-such-cook-log-entry", 404, null)]
    [Arguments("Delete", "no-such-recipe", 404, null)]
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
    public async Task Every_cook_log_endpoint_refuses_a_signed_out_request(string endpoint)
    {
        using var site = EdgeOnlySite.CreateWithMember(Sam, Household);

        var response = await site.CreateClient().SendAsync(BuildRequest(endpoint));

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
        await Assert.That(site.Bus.Invoked).IsEmpty();
    }

    [Test]
    [MethodDataSource(nameof(ListEndpoints))]
    public async Task Every_cook_log_endpoint_answers_an_account_that_is_not_a_member_as_no_such_household_and_asks_nothing_of_the_log(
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

    public static IEnumerable<string> ListEndpoints() => ["List", "Record", "Change", "Delete"];

    private static HttpRequestMessage BuildRequest(string endpoint)
    {
        var (method, path, body) = endpoint switch
        {
            "List" => (HttpMethod.Get, Root, null),
            "Record" => (HttpMethod.Post, Root, (object?)new { cookedOn = "2026-12-05" }),
            "Change" => (HttpMethod.Put, $"{Root}/{EntryId}", new { cookedOn = "2026-12-05" }),
            "Delete" => (HttpMethod.Delete, $"{Root}/{EntryId}", null),
            _ => throw new ArgumentOutOfRangeException(nameof(endpoint)),
        };
        return new HttpRequestMessage(method, path)
        {
            Content = body is null ? null : JsonContent.Create(body),
        };
    }

    /// <summary>The answer the endpoint's message gets: the refusal, or success when there is none.</summary>
    private static void Answer(EdgeOnlySite site, string endpoint, IError? refusal)
    {
        var entry = refusal is null ? Result.Ok(Entry) : Result.Fail<CookLogEntry>(refusal);
        switch (endpoint)
        {
            case "List":
                site.Bus.WhenInvokedMessageOf<ListCookLog>()
                    .RespondWith(Result.Fail<IReadOnlyList<CookLogEntry>>(refusal!));
                break;
            case "Record":
                site.Bus.WhenInvokedMessageOf<RecordCookLogEntry>().RespondWith(entry);
                break;
            case "Change":
                site.Bus.WhenInvokedMessageOf<UpdateCookLogEntry>().RespondWith(entry);
                break;
            case "Delete":
                site.Bus.WhenInvokedMessageOf<DeleteCookLogEntry>(c =>
                        c.RecipeId == RecipeId && c.EntryId == EntryId
                    )
                    .RespondWith(refusal is null ? Result.Ok() : Result.Fail(refusal));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(endpoint));
        }
    }

    private static IError CreateRefusal(string slug, string? reason) =>
        slug switch
        {
            "no-such-recipe" => new NoSuchRecipe(),
            "no-such-cook-log-entry" => new NoSuchCookLogEntry(),
            "cook-log-date-invalid" => new CookLogDateInvalid(
                reason switch
                {
                    "missing" => CookLogDateProblem.Missing,
                    "future" => CookLogDateProblem.Future,
                    _ => CookLogDateProblem.TooOld,
                }
            ),
            "cook-log-scale-invalid" => new CookLogScaleInvalid(CookLogRules.ScalePartMax),
            "cook-log-note-too-long" => new CookLogNoteTooLong(CookLogRules.NoteMaxLength),
            "cook-log-verdict-invalid" => new CookLogVerdictInvalid(
                reason == "unknown-eater"
                    ? CookLogVerdictProblem.UnknownEater
                    : CookLogVerdictProblem.RepeatedEater
            ),
            "week-invalid" => new WeekInvalid(
                reason == "not-monday" ? WeekProblem.NotMonday : WeekProblem.OutOfRange
            ),
            "no-such-planned-meal" => new NoSuchPlannedMeal(),
            "planned-meal-not-a-recipe-meal" => new PlannedMealNotRecipeMeal(),
            "planned-meal-other-recipe" => new PlannedMealRecipeMismatch(),
            "planned-meal-already-recorded" => new PlannedMealAlreadyRecorded(),
            _ => throw new ArgumentOutOfRangeException(nameof(slug)),
        };
}
