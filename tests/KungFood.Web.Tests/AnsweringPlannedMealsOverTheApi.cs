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
using LiveWeekPlansController = KungFood.Web.Controllers.WeekPlansController;

namespace KungFood.Web.Tests;

// The real controllers and handlers behind the API host, with recipes, the cook log and week plans held in memory and a household of two eaters.
public class AnsweringPlannedMealsOverTheApi
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly Guid Household = Guid.NewGuid();
    private static readonly Guid Account = Guid.NewGuid();
    private static readonly Guid Robin = Guid.NewGuid();
    private static readonly Guid Elsewhere = Guid.NewGuid();
    private static readonly DateOnly Week = new(2026, 12, 14);
    private static readonly DateOnly Tuesday = new(2026, 12, 15);
    private static readonly DateOnly Wednesday = new(2026, 12, 16);
    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    [Test]
    public async Task A_week_reads_each_meal_with_an_outcome_none_until_it_is_answered()
    {
        using var site = Site();
        var dal = await MakeRecipe(site, "Dal");
        var meal = await PlanRecipe(site, dal, Tuesday);
        await Plans(site)
            .Add(
                Household,
                Week,
                Body<NewPlannedMeal>("""{"day":"2026-12-16","kind":"EatingOut"}"""),
                CancellationToken.None
            );

        var read = ValueOf(await Plans(site).Get(Household, Week, CancellationToken.None));

        await Assert
            .That(read.Meals.Select(m => m.Outcome))
            .IsEquivalentTo([
                new PlannedOutcomeDetail(PlannedOutcomeKind.None),
                new PlannedOutcomeDetail(PlannedOutcomeKind.None),
            ]);
        await Assert
            .That(JsonSerializer.Serialize(read.Meals.First(m => m.Id == meal).Outcome, Json))
            .IsEqualTo("""{"kind":"None"}""");
    }

    [Test]
    public async Task Recording_a_cook_against_a_planned_meal_is_a_201_and_the_week_reads_it_cooked_with_the_verdicts()
    {
        using var site = Site();
        var dal = await MakeRecipe(site, "Dal");
        var meal = await PlanRecipe(site, dal, Tuesday);

        var recorded = await CookLog(site)
            .Record(
                Household,
                dal,
                Body<NewCookLogEntry>(Entry(meal, Week)),
                CancellationToken.None
            );

        var entry = ValueOf<CookLogEntryDetail>(recorded);
        var outcome = ValueOf(await Plans(site).Get(Household, Week, CancellationToken.None))
            .Meals.Single()
            .Outcome;
        await Assert.That(StatusOf(recorded)).IsEqualTo(StatusCodes.Status201Created);
        await Assert
            .That(JsonSerializer.Serialize(outcome, Json))
            .IsEqualTo(
                $$"""{"kind":"Cooked","entryId":"{{entry.Id}}","cookedOn":"{{Today.AddDays(-1):yyyy-MM-dd}}","verdicts":[{"eaterId":"{{Robin}}","eaterName":"Robin","verdict":"Refused"},{"eaterId":"{{Account}}","eaterName":"Sam","verdict":"Loved"}]}"""
            );
    }

    [Test]
    public async Task A_second_entry_against_the_meal_is_a_409_and_the_recipe_keeps_the_first()
    {
        using var site = Site();
        var dal = await MakeRecipe(site, "Dal");
        var meal = await PlanRecipe(site, dal, Tuesday);
        var first = ValueOf<CookLogEntryDetail>(
            await CookLog(site)
                .Record(
                    Household,
                    dal,
                    Body<NewCookLogEntry>(Entry(meal, Week)),
                    CancellationToken.None
                )
        );

        var second = await CookLog(site)
            .Record(
                Household,
                dal,
                Body<NewCookLogEntry>(Entry(meal, Week)),
                CancellationToken.None
            );

        await Assert.That(StatusOf(second)).IsEqualTo(StatusCodes.Status409Conflict);
        await Assert
            .That(ProblemOf(second).Type)
            .IsEqualTo("urn:kungfood:problem:planned-meal-already-recorded");
        var listed = ValueOf<IReadOnlyList<CookLogEntryDetail>>(
            await CookLog(site).List(Household, dal, CancellationToken.None)
        );
        await Assert.That(listed.Select(e => e.Id)).IsEquivalentTo([first.Id]);
    }

    [Test]
    public async Task Deleting_the_entry_makes_the_meal_read_none_again()
    {
        using var site = Site();
        var dal = await MakeRecipe(site, "Dal");
        var meal = await PlanRecipe(site, dal, Tuesday);
        var entry = ValueOf<CookLogEntryDetail>(
            await CookLog(site)
                .Record(
                    Household,
                    dal,
                    Body<NewCookLogEntry>(Entry(meal, Week)),
                    CancellationToken.None
                )
        );

        await CookLog(site).Delete(Household, dal, entry.Id, CancellationToken.None);

        var outcome = ValueOf(await Plans(site).Get(Household, Week, CancellationToken.None))
            .Meals.Single()
            .Outcome;
        await Assert.That(outcome.Kind).IsEqualTo(PlannedOutcomeKind.None);
    }

    [Test]
    public async Task A_meal_of_another_recipe_eating_out_and_leftovers_are_each_a_409_to_record()
    {
        using var site = Site();
        var dal = await MakeRecipe(site, "Dal");
        var soup = await MakeRecipe(site, "Soup");
        var dalMeal = await PlanRecipe(site, dal, Tuesday);
        var week = ValueOf(
            await Plans(site)
                .Add(
                    Household,
                    Week,
                    Body<NewPlannedMeal>("""{"day":"2026-12-16","kind":"EatingOut"}"""),
                    CancellationToken.None
                )
        );
        var eatingOut = week.Meals.Single(m => m.Kind == PlannedMealType.EatingOut).Id;
        var leftovers = ValueOf(
            await Plans(site)
                .Add(
                    Household,
                    Week,
                    Body<NewPlannedMeal>(
                        $$"""{"day":"2026-12-17","kind":"Leftovers","leftoversOf":"{{dalMeal}}"}"""
                    ),
                    CancellationToken.None
                )
        )
            .Meals.Single(m => m.Kind == PlannedMealType.Leftovers)
            .Id;

        var other = await CookLog(site)
            .Record(
                Household,
                soup,
                Body<NewCookLogEntry>(Entry(dalMeal, Week)),
                CancellationToken.None
            );
        var out_ = await CookLog(site)
            .Record(
                Household,
                dal,
                Body<NewCookLogEntry>(Entry(eatingOut, Week)),
                CancellationToken.None
            );
        var left = await CookLog(site)
            .Record(
                Household,
                dal,
                Body<NewCookLogEntry>(Entry(leftovers, Week)),
                CancellationToken.None
            );

        await Assert
            .That(ProblemOf(other).Type)
            .IsEqualTo("urn:kungfood:problem:planned-meal-other-recipe");
        await Assert
            .That(ProblemOf(out_).Type)
            .IsEqualTo("urn:kungfood:problem:planned-meal-not-a-recipe-meal");
        await Assert
            .That(ProblemOf(left).Type)
            .IsEqualTo("urn:kungfood:problem:planned-meal-not-a-recipe-meal");
        foreach (var refused in new[] { other, out_, left })
            await Assert.That(StatusOf(refused)).IsEqualTo(StatusCodes.Status409Conflict);
    }

    [Test]
    public async Task A_meal_the_household_does_not_have_a_week_that_is_not_a_monday_and_another_household_are_refused()
    {
        using var site = Site();
        var dal = await MakeRecipe(site, "Dal");
        var meal = await PlanRecipe(site, dal, Tuesday);
        var theirs = CookLog(site, Elsewhere);

        var unknown = await CookLog(site)
            .Record(
                Household,
                dal,
                Body<NewCookLogEntry>(Entry(Guid.NewGuid(), Week)),
                CancellationToken.None
            );
        var notMonday = await CookLog(site)
            .Record(
                Household,
                dal,
                Body<NewCookLogEntry>(Entry(meal, Tuesday)),
                CancellationToken.None
            );
        var stranger = await theirs.Record(
            Elsewhere,
            dal,
            Body<NewCookLogEntry>(Entry(meal, Week)),
            CancellationToken.None
        );

        await Assert
            .That(ProblemOf(unknown).Type)
            .IsEqualTo("urn:kungfood:problem:no-such-planned-meal");
        await Assert.That(StatusOf(unknown)).IsEqualTo(StatusCodes.Status404NotFound);
        await Assert.That(ProblemOf(notMonday).Type).IsEqualTo("urn:kungfood:problem:week-invalid");
        await Assert.That(StatusOf(notMonday)).IsEqualTo(StatusCodes.Status400BadRequest);
        await Assert.That(StatusOf(stranger)).IsEqualTo(StatusCodes.Status404NotFound);
    }

    [Test]
    public async Task Skipping_a_meal_is_a_200_that_reads_it_skipped_and_undoing_reads_it_none()
    {
        using var site = Site();
        var dal = await MakeRecipe(site, "Dal");
        var meal = await PlanRecipe(site, dal, Tuesday);

        var skipped = await Skip(site, meal, true, Wednesday);
        var undone = await Skip(site, meal, false, Wednesday);

        await Assert.That(StatusOf(skipped)).IsEqualTo(StatusCodes.Status200OK);
        await Assert
            .That(JsonSerializer.Serialize(ValueOf(skipped).Meals.Single().Outcome, Json))
            .IsEqualTo("""{"kind":"Skipped"}""");
        await Assert
            .That(ValueOf(undone).Meals.Single().Outcome.Kind)
            .IsEqualTo(PlannedOutcomeKind.None);
    }

    [Test]
    public async Task Skipping_before_the_day_a_recorded_meal_eating_out_and_a_stranger_s_meal_are_refused()
    {
        using var site = Site();
        var dal = await MakeRecipe(site, "Dal");
        var meal = await PlanRecipe(site, dal, Tuesday);
        var eatingOut = ValueOf(
            await Plans(site)
                .Add(
                    Household,
                    Week,
                    Body<NewPlannedMeal>("""{"day":"2026-12-16","kind":"EatingOut"}"""),
                    CancellationToken.None
                )
        )
            .Meals.Single(m => m.Kind == PlannedMealType.EatingOut)
            .Id;

        var early = await Skip(site, meal, true, Week);
        var out_ = await Skip(site, eatingOut, true, Wednesday);
        var unknown = await Skip(site, Guid.NewGuid(), true, Wednesday);
        var notMonday = await Plans(site)
            .Skip(
                Household,
                Tuesday,
                meal,
                Body<PlannedMealSkip>($$"""{"skipped":true,"today":"2026-12-16"}"""),
                CancellationToken.None
            );
        var stranger = await Plans(site, Elsewhere)
            .Skip(
                Elsewhere,
                Week,
                meal,
                Body<PlannedMealSkip>($$"""{"skipped":true,"today":"2026-12-16"}"""),
                CancellationToken.None
            );
        await CookLog(site)
            .Record(
                Household,
                dal,
                Body<NewCookLogEntry>(Entry(meal, Week)),
                CancellationToken.None
            );
        var recorded = await Skip(site, meal, true, Wednesday);

        await Assert
            .That(ProblemOf(early).Type)
            .IsEqualTo("urn:kungfood:problem:planned-meal-in-the-future");
        await Assert
            .That(ProblemOf(out_).Type)
            .IsEqualTo("urn:kungfood:problem:planned-meal-not-a-recipe-meal");
        await Assert
            .That(ProblemOf(unknown).Type)
            .IsEqualTo("urn:kungfood:problem:no-such-planned-meal");
        await Assert.That(ProblemOf(notMonday).Type).IsEqualTo("urn:kungfood:problem:week-invalid");
        await Assert.That(StatusOf(stranger)).IsEqualTo(StatusCodes.Status404NotFound);
        await Assert
            .That(ProblemOf(recorded).Type)
            .IsEqualTo("urn:kungfood:problem:planned-meal-already-recorded");
        await Assert.That(StatusOf(early)).IsEqualTo(StatusCodes.Status409Conflict);
        await Assert.That(StatusOf(recorded)).IsEqualTo(StatusCodes.Status409Conflict);
    }

    [Test]
    public async Task Recording_against_a_skipped_meal_reads_it_cooked()
    {
        using var site = Site();
        var dal = await MakeRecipe(site, "Dal");
        var meal = await PlanRecipe(site, dal, Tuesday);
        await Skip(site, meal, true, Wednesday);

        await CookLog(site)
            .Record(
                Household,
                dal,
                Body<NewCookLogEntry>(Entry(meal, Week)),
                CancellationToken.None
            );

        var outcome = ValueOf(await Plans(site).Get(Household, Week, CancellationToken.None))
            .Meals.Single()
            .Outcome;
        await Assert.That(outcome.Kind).IsEqualTo(PlannedOutcomeKind.Cooked);
    }

    [Test]
    public async Task Skipping_refuses_a_signed_out_request()
    {
        using var site = new BuiltSite();
        using var client = site.CreateClient();
        var request = new HttpRequestMessage(
            HttpMethod.Put,
            $"/api/households/{Guid.NewGuid()}/week-plans/2026-12-14/meals/{Guid.NewGuid()}/skipped"
        );
        request.Headers.Add("X-KF-Request", "1");

        var response = await client.SendAsync(request);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.Unauthorized);
    }

    private static string Entry(Guid mealId, DateOnly week) =>
        $$$"""{"cookedOn":"{{{Today.AddDays(-1):yyyy-MM-dd}}}","verdicts":[{"eaterId":"{{{Account}}}","verdict":"Loved"},{"eaterId":"{{{Robin}}}","verdict":"Refused"}],"plannedMeal":{"week":"{{{week:yyyy-MM-dd}}}","mealId":"{{{mealId}}}"}}""";

    private static async Task<Guid> PlanRecipe(
        WebApplicationFactory<Program> site,
        Guid recipe,
        DateOnly day
    )
    {
        var added = await Plans(site)
            .Add(
                Household,
                Week,
                Body<NewPlannedMeal>(
                    $$"""{"day":"{{day:yyyy-MM-dd}}","kind":"Recipe","recipeId":"{{recipe}}"}"""
                ),
                CancellationToken.None
            );
        return ValueOf(added).Meals.Single(m => m.RecipeId == recipe).Id;
    }

    private static Task<ActionResult<WeekPlanDetail>> Skip(
        WebApplicationFactory<Program> site,
        Guid meal,
        bool skipped,
        DateOnly today
    ) =>
        Plans(site)
            .Skip(
                Household,
                Week,
                meal,
                Body<PlannedMealSkip>(
                    JsonSerializer.Serialize(new { skipped, today = $"{today:yyyy-MM-dd}" }, Json)
                ),
                CancellationToken.None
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

    private static LiveWeekPlansController Plans(
        WebApplicationFactory<Program> site,
        Guid? household = null
    )
    {
        var http = HttpOf(site, household ?? Household);
        return new LiveWeekPlansController(http.RequestServices.GetRequiredService<IMessageBus>())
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

    private static WeekPlanDetail ValueOf(ActionResult<WeekPlanDetail> result) =>
        ValueOf<WeekPlanDetail>(result);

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
                    householdId == AnsweringPlannedMealsOverTheApi.Household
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
                householdId == AnsweringPlannedMealsOverTheApi.Household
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
