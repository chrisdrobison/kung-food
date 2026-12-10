using System.Net;
using System.Text.Json;
using KungFood.Contracts;
using KungFood.Domain.Eaters;
using KungFood.Domain.Households;
using KungFood.Repositories;
using KungFood.Testing;
using KungFood.Web.Auth;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Wolverine;
using LiveCookLogController = KungFood.Web.Controllers.CookLogController;
using LiveRecipesController = KungFood.Web.Controllers.RecipesController;

namespace KungFood.Web.Tests;

// The real controllers and handlers behind the API host, with recipes and the cook log held in memory and a household of two eaters.
public class CookLogOverTheApi
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly Guid Household = Guid.NewGuid();
    private static readonly Guid Account = Guid.NewGuid();
    private static readonly Guid Robin = Guid.NewGuid();
    private static readonly Guid Elsewhere = Guid.NewGuid();

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    [Test]
    public async Task Recording_a_cook_is_a_201_and_the_recipe_and_the_list_show_it()
    {
        using var site = Site();
        var recipe = await MakeRecipe(site, "Chili");
        var body = $$"""
            {"cookedOn":"{{Today.AddDays(
                -2
            ):yyyy-MM-dd}}","scale":{"numerator":3,"denominator":2},"note":" Good ",
             "verdicts":[{"eaterId":"{{Account}}","verdict":"Loved"},{"eaterId":"{{Robin}}","verdict":"Refused","note":"Too spicy"}]}
            """;

        var recorded = await CookLog(site)
            .Record(Household, recipe, Body<NewCookLogEntry>(body), CancellationToken.None);

        var route = (CreatedAtRouteResult)recorded.Result!;
        var entry = ValueOf<CookLogEntryDetail>(recorded);
        await Assert.That(StatusOf(recorded)).IsEqualTo(StatusCodes.Status201Created);
        await Assert.That(route.RouteName).IsEqualTo("ListCookLog");
        await Assert
            .That(
                JsonSerializer.Serialize(entry with { RecordedAt = DateTimeOffset.UnixEpoch }, Json)
            )
            .IsEqualTo(
                $$"""{"id":"{{entry.Id}}","cookedOn":"{{Today.AddDays(-2):yyyy-MM-dd}}","scale":{"numerator":3,"denominator":2},"recordedBy":"{{Account}}","recordedAt":"1970-01-01T00:00:00+00:00","verdicts":[{"eaterId":"{{Robin}}","eaterName":"Robin","verdict":"Refused","note":"Too spicy"},{"eaterId":"{{Account}}","eaterName":"Sam","verdict":"Loved"}],"note":"Good"}"""
            );
        var read = ValueOf<RecipeDetail>(
            await Recipes(site).Get(Household, recipe, CancellationToken.None)
        );
        await Assert
            .That(JsonSerializer.Serialize(read.CookLog, Json))
            .IsEqualTo(
                $$"""{"lastCookedOn":"{{Today.AddDays(-2):yyyy-MM-dd}}","timesCooked":1,"verdicts":[{"eaterId":"{{Robin}}","eaterName":"Robin","verdict":"Refused","cookedOn":"{{Today.AddDays(-2):yyyy-MM-dd}}","note":"Too spicy"},{"eaterId":"{{Account}}","eaterName":"Sam","verdict":"Loved","cookedOn":"{{Today.AddDays(-2):yyyy-MM-dd}}"}]}"""
            );
        var listed = ValueOf<IReadOnlyList<RecipeListItem>>(
            await Recipes(site).List(Household, null, null, CancellationToken.None)
        );
        await Assert.That(listed.Single().LastCookedOn).IsEqualTo(Today.AddDays(-2));
    }

    [Test]
    public async Task A_recipe_never_cooked_has_no_cook_log_member_and_no_last_cooked()
    {
        using var site = Site();
        var recipe = await MakeRecipe(site, "Chili");

        var read = ValueOf<RecipeDetail>(
            await Recipes(site).Get(Household, recipe, CancellationToken.None)
        );
        var listed = ValueOf<IReadOnlyList<RecipeListItem>>(
            await Recipes(site).List(Household, null, null, CancellationToken.None)
        );

        await Assert.That(JsonSerializer.Serialize(read, Json)).DoesNotContain("cookLog");
        await Assert.That(JsonSerializer.Serialize(listed, Json)).DoesNotContain("lastCookedOn");
        await Assert
            .That(
                ValueOf<IReadOnlyList<CookLogEntryDetail>>(
                    await CookLog(site).List(Household, recipe, CancellationToken.None)
                )
            )
            .IsEmpty();
    }

    [Test]
    public async Task The_entries_are_listed_newest_first_and_changing_one_is_a_200()
    {
        using var site = Site();
        var recipe = await MakeRecipe(site, "Chili");
        var log = CookLog(site);
        var older = await Record(
            log,
            recipe,
            $$"""{"cookedOn":"{{Today.AddDays(-9):yyyy-MM-dd}}"}"""
        );
        var newer = await Record(log, recipe, $$"""{"cookedOn":"{{Today:yyyy-MM-dd}}"}""");

        var changed = await log.Change(
            Household,
            recipe,
            older.Id,
            Body<CookLogEntryChanges>(
                $$"""{"cookedOn":"{{Today.AddDays(-1):yyyy-MM-dd}}","note":"Edited","verdicts":[{"eaterId":"{{Robin}}","verdict":"Liked"}]}"""
            ),
            CancellationToken.None
        );
        var listed = ValueOf<IReadOnlyList<CookLogEntryDetail>>(
            await log.List(Household, recipe, CancellationToken.None)
        );

        await Assert.That(StatusOf(changed)).IsEqualTo(StatusCodes.Status200OK);
        await Assert
            .That(ValueOf<CookLogEntryDetail>(changed).Verdicts.Single().Verdict)
            .IsEqualTo(CookLogVerdictKind.Liked);
        await Assert.That(listed.Select(e => e.Id).SequenceEqual([newer.Id, older.Id])).IsTrue();
        await Assert.That(listed[1].Note).IsEqualTo("Edited");
        await Assert.That(listed[1].Scale).IsEqualTo(new Fraction(1, 1));
    }

    [Test]
    public async Task Deleting_an_entry_is_a_204_and_a_second_delete_is_a_404()
    {
        using var site = Site();
        var recipe = await MakeRecipe(site, "Chili");
        var log = CookLog(site);
        var entry = await Record(log, recipe, $$"""{"cookedOn":"{{Today:yyyy-MM-dd}}"}""");

        var deleted = await log.Delete(Household, recipe, entry.Id, CancellationToken.None);
        var again = await log.Delete(Household, recipe, entry.Id, CancellationToken.None);

        await Assert.That(deleted).IsTypeOf<NoContentResult>();
        await Assert.That(StatusOf(again)).IsEqualTo(StatusCodes.Status404NotFound);
        await Assert
            .That(ProblemOf(again).Type)
            .IsEqualTo("urn:kungfood:problem:no-such-cook-log-entry");
    }

    [Test]
    public async Task A_date_in_the_future_is_a_400_with_a_plain_reason()
    {
        using var site = Site();
        var recipe = await MakeRecipe(site, "Chili");

        var refused = await CookLog(site)
            .Record(
                Household,
                recipe,
                Body<NewCookLogEntry>($$"""{"cookedOn":"{{Today.AddDays(3):yyyy-MM-dd}}"}"""),
                CancellationToken.None
            );

        var problem = ProblemOf(refused);
        await Assert.That(StatusOf(refused)).IsEqualTo(StatusCodes.Status400BadRequest);
        await Assert.That(problem.Type).IsEqualTo("urn:kungfood:problem:cook-log-date-invalid");
        await Assert.That(problem.Extensions["reason"]).IsEqualTo("future");
        await Assert
            .That(problem.Detail)
            .IsEqualTo("A recipe cannot have been cooked in the future.");
    }

    [Test]
    [Arguments("""{}""", "cook-log-date-invalid", "missing")]
    [Arguments("""{"cookedOn":"1899-12-31"}""", "cook-log-date-invalid", "too-old")]
    public async Task A_missing_or_ancient_date_is_a_400_with_its_reason(
        string body,
        string slug,
        string reason
    )
    {
        using var site = Site();
        var recipe = await MakeRecipe(site, "Chili");

        var refused = await CookLog(site)
            .Record(Household, recipe, Body<NewCookLogEntry>(body), CancellationToken.None);

        await Assert.That(StatusOf(refused)).IsEqualTo(StatusCodes.Status400BadRequest);
        await Assert.That(ProblemOf(refused).Type).IsEqualTo($"urn:kungfood:problem:{slug}");
        await Assert.That(ProblemOf(refused).Extensions["reason"]).IsEqualTo(reason);
    }

    [Test]
    public async Task A_bad_scale_a_long_note_and_a_stranger_s_verdict_are_each_a_400()
    {
        using var site = Site();
        var recipe = await MakeRecipe(site, "Chili");
        var log = CookLog(site);
        var on = $"{Today:yyyy-MM-dd}";

        var scale = await log.Record(
            Household,
            recipe,
            Body<NewCookLogEntry>(
                $$$"""{"cookedOn":"{{{on}}}","scale":{"numerator":0,"denominator":1}}"""
            ),
            CancellationToken.None
        );
        var note = await log.Record(
            Household,
            recipe,
            Body<NewCookLogEntry>($$"""{"cookedOn":"{{on}}","note":"{{new string('n', 1001)}}"}"""),
            CancellationToken.None
        );
        var stranger = await log.Record(
            Household,
            recipe,
            Body<NewCookLogEntry>(
                $$"""{"cookedOn":"{{on}}","verdicts":[{"eaterId":"{{Guid.NewGuid()}}","verdict":"Liked"}]}"""
            ),
            CancellationToken.None
        );
        var twice = await log.Record(
            Household,
            recipe,
            Body<NewCookLogEntry>(
                $$"""{"cookedOn":"{{on}}","verdicts":[{"eaterId":"{{Robin}}","verdict":"Liked"},{"eaterId":"{{Robin}}","verdict":"Loved"}]}"""
            ),
            CancellationToken.None
        );

        await Assert
            .That(ProblemOf(scale).Type)
            .IsEqualTo("urn:kungfood:problem:cook-log-scale-invalid");
        await Assert
            .That(ProblemOf(note).Type)
            .IsEqualTo("urn:kungfood:problem:cook-log-note-too-long");
        await Assert
            .That(ProblemOf(stranger).Type)
            .IsEqualTo("urn:kungfood:problem:cook-log-verdict-invalid");
        await Assert.That(ProblemOf(stranger).Extensions["reason"]).IsEqualTo("unknown-eater");
        await Assert.That(ProblemOf(twice).Extensions["reason"]).IsEqualTo("repeated-eater");
        foreach (
            var refused in new[]
            {
                StatusOf(scale),
                StatusOf(note),
                StatusOf(stranger),
                StatusOf(twice),
            }
        )
            await Assert.That(refused).IsEqualTo(StatusCodes.Status400BadRequest);
    }

    [Test]
    public async Task A_verdict_that_is_not_one_of_the_four_is_not_read()
    {
        var read = () =>
            Body<NewCookLogEntry>(
                """{"cookedOn":"2026-01-01","verdicts":[{"eaterId":"00000000-0000-0000-0000-000000000001","verdict":"Adored"}]}"""
            );

        await Assert.That(read).Throws<JsonException>();
    }

    [Test]
    public async Task Deleting_the_recipe_takes_its_cook_log_with_it()
    {
        using var site = Site();
        var recipe = await MakeRecipe(site, "Chili");
        var log = CookLog(site);
        await Record(log, recipe, $$"""{"cookedOn":"{{Today:yyyy-MM-dd}}"}""");

        await Recipes(site).Delete(Household, recipe, CancellationToken.None);
        var listed = await log.List(Household, recipe, CancellationToken.None);

        await Assert.That(StatusOf(listed)).IsEqualTo(StatusCodes.Status404NotFound);
        await Assert.That(ProblemOf(listed).Type).IsEqualTo("urn:kungfood:problem:no-such-recipe");
    }

    [Test]
    public async Task Another_household_gets_a_404_for_every_cook_log_endpoint_of_this_one()
    {
        using var site = Site();
        var recipe = await MakeRecipe(site, "Chili");
        var entry = await Record(
            CookLog(site),
            recipe,
            $$"""{"cookedOn":"{{Today:yyyy-MM-dd}}"}"""
        );
        var theirs = CookLog(site, Elsewhere);

        var refusals = new[]
        {
            StatusOf(await theirs.List(Elsewhere, recipe, CancellationToken.None)),
            StatusOf(
                await theirs.Record(
                    Elsewhere,
                    recipe,
                    Body<NewCookLogEntry>($$"""{"cookedOn":"{{Today:yyyy-MM-dd}}"}"""),
                    CancellationToken.None
                )
            ),
            StatusOf(
                await theirs.Change(
                    Elsewhere,
                    recipe,
                    entry.Id,
                    Body<CookLogEntryChanges>($$"""{"cookedOn":"{{Today:yyyy-MM-dd}}"}"""),
                    CancellationToken.None
                )
            ),
            StatusOf(await theirs.Delete(Elsewhere, recipe, entry.Id, CancellationToken.None)),
        };

        await Assert
            .That(refusals)
            .IsEquivalentTo(Enumerable.Repeat(StatusCodes.Status404NotFound, 4));
        await Assert
            .That(
                ValueOf<IReadOnlyList<CookLogEntryDetail>>(
                    await CookLog(site).List(Household, recipe, CancellationToken.None)
                ).Count
            )
            .IsEqualTo(1);
    }

    [Test]
    [Arguments("GET", "")]
    [Arguments("POST", "")]
    [Arguments("PUT", "/{e}")]
    [Arguments("DELETE", "/{e}")]
    public async Task Every_cook_log_endpoint_refuses_a_signed_out_request(
        string method,
        string path
    )
    {
        using var site = new BuiltSite();
        using var client = site.CreateClient();
        var request = new HttpRequestMessage(
            new HttpMethod(method),
            $"/api/households/{Guid.NewGuid()}/recipes/{Guid.NewGuid()}/cook-log{path.Replace("{e}", Guid.NewGuid().ToString())}"
        );
        request.Headers.Add("X-KF-Request", "1");

        var response = await client.SendAsync(request);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }

    private static async Task<CookLogEntryDetail> Record(
        LiveCookLogController log,
        Guid recipe,
        string body
    ) =>
        ValueOf<CookLogEntryDetail>(
            await log.Record(Household, recipe, Body<NewCookLogEntry>(body), CancellationToken.None)
        );

    private static async Task<Guid> MakeRecipe(WebApplicationFactory<Program> site, string title)
    {
        var created = await Recipes(site)
            .Create(
                Household,
                Body<NewRecipe>(JsonSerializer.Serialize(new { title }, Json)),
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
                services.RemoveAll<ICookLogRepository>();
                services.AddSingleton<ICookLogRepository, InMemoryCookLogRepository>();
                services.RemoveAll<IHouseholdRepository>();
                services.RemoveAll<IEaterRepository>();
                services.AddSingleton<HouseholdOfTwo>();
                services.AddSingleton<IHouseholdRepository>(sp =>
                    sp.GetRequiredService<HouseholdOfTwo>()
                );
                services.AddSingleton<IEaterRepository>(sp =>
                    sp.GetRequiredService<HouseholdOfTwo>()
                );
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

    private static LiveCookLogController CookLog(
        WebApplicationFactory<Program> site,
        Guid? household = null
    )
    {
        var http = HttpOf(site, household ?? Household);
        return new LiveCookLogController(http.RequestServices.GetRequiredService<IMessageBus>())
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

    // Sam the member and Robin, an eater with no login, in the one household the spec uses; any other household has nobody.
    private sealed class HouseholdOfTwo : IHouseholdRepository, IEaterRepository
    {
        public Task<Household?> FindAsync(
            Guid householdId,
            CancellationToken cancellationToken = default
        ) =>
            Task.FromResult<Household?>(
                new Household(
                    householdId,
                    "Test",
                    householdId == CookLogOverTheApi.Household
                        ?
                        [
                            new Member(
                                Account,
                                "Sam",
                                KungFood.Domain.Households.HouseholdRole.Owner
                            ),
                        ]
                        : []
                )
            );

        public Task<bool> IsMemberAsync(
            Guid householdId,
            Guid accountId,
            CancellationToken cancellationToken = default
        ) => Task.FromResult(true);

        public Task<IReadOnlyList<Household>> ForAccountAsync(
            Guid accountId,
            CancellationToken cancellationToken = default
        ) => throw new NotSupportedException();

        public Task<IReadOnlyList<Eater>> ListAsync(
            Guid householdId,
            CancellationToken cancellationToken = default
        ) =>
            Task.FromResult<IReadOnlyList<Eater>>(
                householdId == CookLogOverTheApi.Household
                    ? [new Eater(Robin, "Robin", null, [])]
                    : []
            );

        public Task<Eater?> FindAsync(
            Guid householdId,
            Guid eaterId,
            CancellationToken cancellationToken = default
        ) => throw new NotSupportedException();

        public Task SaveAsync(
            Guid householdId,
            Eater eater,
            CancellationToken cancellationToken = default
        ) => throw new NotSupportedException();

        public Task<bool> RemoveAsync(
            Guid householdId,
            Guid eaterId,
            CancellationToken cancellationToken = default
        ) => throw new NotSupportedException();
    }
}
