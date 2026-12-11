using System.Text.Json;
using KungFood.Contracts;
using KungFood.Domain.Eaters;
using KungFood.Domain.Households;
using KungFood.Repositories;
using KungFood.Web.Auth;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Wolverine;
using LiveEatersController = KungFood.Web.Controllers.EatersController;
using LiveFoodsController = KungFood.Web.Controllers.FoodsController;
using LiveRecipesController = KungFood.Web.Controllers.RecipesController;
using LiveWeekPlansController = KungFood.Web.Controllers.WeekPlansController;

namespace KungFood.Web.Tests;

// The real controllers and handlers behind the API host, with recipes held in memory and a household of Sam, a member, and Robin, who has no login.
public class FoodsAnEaterDoesNotEatOverTheApi
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly Guid Household = Guid.NewGuid();
    private static readonly Guid Account = Guid.NewGuid();
    private static readonly Guid Robin = Guid.NewGuid();
    private static readonly DateOnly Week = new(2026, 12, 14);

    [Test]
    public async Task Setting_the_foods_answers_the_eater_with_the_foods_named_allergies_first()
    {
        using var site = Site();

        var set = await Eaters(site)
            .SetFoods(
                Household,
                Robin,
                Body<EaterFoodsChanges>(
                    """{"foods":[{"food":"green-onion","kind":"Avoids"},{"food":"peanut","kind":"Allergy"}]}"""
                ),
                CancellationToken.None
            );

        await Assert.That(StatusOf(set)).IsEqualTo(StatusCodes.Status200OK);
        await Assert
            .That(JsonSerializer.Serialize(ValueOf(set), Json))
            .IsEqualTo(
                $$"""{"id":"{{Robin}}","name":"Robin","hasLogin":false,"dietaryFlags":[],"foods":[{"food":"peanut","name":"Peanut","kind":"Allergy"},{"food":"green-onion","name":"Green onion","kind":"Avoids"}]}"""
            );
    }

    [Test]
    public async Task The_list_and_a_read_of_the_eater_carry_the_foods_and_an_empty_list_clears_them()
    {
        using var site = Site();
        var eaters = Eaters(site);
        await eaters.SetFoods(
            Household,
            Robin,
            Body<EaterFoodsChanges>("""{"foods":[{"food":"peanut","kind":"Allergy"}]}"""),
            CancellationToken.None
        );

        var read = await eaters.Get(Household, Robin, CancellationToken.None);
        var listed = await eaters.List(Household, CancellationToken.None);
        var cleared = await eaters.SetFoods(
            Household,
            Robin,
            Body<EaterFoodsChanges>("""{"foods":[]}"""),
            CancellationToken.None
        );
        var omitted = await eaters.SetFoods(
            Household,
            Account,
            Body<EaterFoodsChanges>("{}"),
            CancellationToken.None
        );

        await Assert.That(ValueOf(read).Foods.Single().Food).IsEqualTo("peanut");
        await Assert
            .That(ValueOf(listed).Single(e => e.Id == Robin).Foods.Single().Name)
            .IsEqualTo("Peanut");
        await Assert.That(ValueOf(listed).Single(e => e.Id == Account).Foods).IsEmpty();
        await Assert.That(ValueOf(cleared).Foods).IsEmpty();
        await Assert.That(ValueOf(omitted).Foods).IsEmpty();
    }

    [Test]
    [Arguments(
        """{"foods":[{"food":"not-a-food","kind":"Avoids"}]}""",
        "unknown-food",
        "not-a-food"
    )]
    [Arguments(
        """{"foods":[{"food":"peanut","kind":"Avoids"},{"food":"peanut","kind":"Allergy"}]}""",
        "food-repeated",
        "peanut"
    )]
    [Arguments("""{"foods":[{"kind":"Avoids"}]}""", "unknown-food", "")]
    public async Task A_list_with_a_bad_food_is_a_400_with_the_reason_and_changes_nothing(
        string body,
        string reason,
        string food
    )
    {
        using var site = Site();
        var eaters = Eaters(site);
        await eaters.SetFoods(
            Household,
            Robin,
            Body<EaterFoodsChanges>("""{"foods":[{"food":"mushroom","kind":"Avoids"}]}"""),
            CancellationToken.None
        );

        var refused = await eaters.SetFoods(
            Household,
            Robin,
            Body<EaterFoodsChanges>(body),
            CancellationToken.None
        );

        var problem = ProblemOf(refused);
        await Assert.That(StatusOf(refused)).IsEqualTo(StatusCodes.Status400BadRequest);
        await Assert.That(problem.Type).IsEqualTo("urn:kungfood:problem:eater-foods-invalid");
        await Assert.That(problem.Extensions["reason"]?.ToString()).IsEqualTo(reason);
        await Assert
            .That(problem.Extensions.TryGetValue("food", out var named) ? named?.ToString() : "")
            .IsEqualTo(food);
        await Assert
            .That(
                ValueOf(await eaters.Get(Household, Robin, CancellationToken.None))
                    .Foods.Single()
                    .Food
            )
            .IsEqualTo("mushroom");
    }

    [Test]
    public async Task More_than_fifty_foods_is_a_too_many_400()
    {
        using var site = Site();
        var foods = string.Join(
            ",",
            Enumerable.Range(0, 51).Select(i => $$"""{"food":"f{{i}}","kind":"Avoids"}""")
        );

        var refused = await Eaters(site)
            .SetFoods(
                Household,
                Robin,
                Body<EaterFoodsChanges>($$"""{"foods":[{{foods}}]}"""),
                CancellationToken.None
            );

        await Assert.That(StatusOf(refused)).IsEqualTo(StatusCodes.Status400BadRequest);
        await Assert
            .That(ProblemOf(refused).Extensions["reason"]?.ToString())
            .IsEqualTo("too-many");
    }

    [Test]
    public async Task An_eater_who_is_not_in_the_household_is_a_404()
    {
        using var site = Site();

        var refused = await Eaters(site)
            .SetFoods(
                Household,
                Guid.NewGuid(),
                Body<EaterFoodsChanges>("""{"foods":[]}"""),
                CancellationToken.None
            );

        await Assert.That(StatusOf(refused)).IsEqualTo(StatusCodes.Status404NotFound);
        await Assert.That(ProblemOf(refused).Type).IsEqualTo("urn:kungfood:problem:no-such-eater");
    }

    [Test]
    [Arguments("""{"foods":[{"food":"peanut","kind":"Dislikes"}]}""")]
    [Arguments("""{"foods":[{"food":"peanut"}]}""")]
    public async Task A_missing_or_unknown_kind_cannot_be_read_as_a_request(string body)
    {
        await Assert.That(() => Body<EaterFoodsChanges>(body)).Throws<JsonException>();
    }

    [Test]
    public async Task A_search_answers_the_foods_best_match_first_and_a_blank_search_none()
    {
        using var site = Site();
        var foods = Foods(site);

        var found = await foods.Search(Household, "scallion", CancellationToken.None);
        var blank = await foods.Search(Household, " ", CancellationToken.None);
        var absent = await foods.Search(Household, null, CancellationToken.None);

        await Assert.That(StatusOf(found)).IsEqualTo(StatusCodes.Status200OK);
        await Assert
            .That(JsonSerializer.Serialize(ValueOf(found).First(), Json))
            .IsEqualTo(
                """{"id":"green-onion","name":"Green onion","category":"Vegetable","aisle":"Produce"}"""
            );
        await Assert.That(ValueOf(blank)).IsEmpty();
        await Assert.That(ValueOf(absent)).IsEmpty();
    }

    [Test]
    public async Task A_recipe_read_names_the_conflicts_and_an_answer_to_a_create_has_none()
    {
        using var site = Site();
        var recipes = Recipes(site);
        await Eaters(site)
            .SetFoods(
                Household,
                Robin,
                Body<EaterFoodsChanges>("""{"foods":[{"food":"peanut","kind":"Allergy"}]}"""),
                CancellationToken.None
            );

        var created = await recipes.Create(
            Household,
            Body<NewRecipe>(
                """{"title":"Satay","ingredientGroups":[{"lines":[{"text":"1/2 cup peanuts"},{"text":"2 tbsp soy sauce"}]}]}"""
            ),
            CancellationToken.None
        );
        var id = ValueOf(created).Id;
        var read = ValueOf(await recipes.Get(Household, id, CancellationToken.None));

        var line = read.IngredientGroups![0].Lines[0].Id;
        await Assert.That(ValueOf(created).FoodConflicts).IsNull();
        await Assert.That(ValueOf(created).HouseholdAvoidsFoods).IsNull();
        await Assert.That(read.HouseholdAvoidsFoods).IsTrue();
        await Assert
            .That(JsonSerializer.Serialize(read.FoodConflicts, Json))
            .IsEqualTo(
                $$"""[{"eaterId":"{{Robin}}","eaterName":"Robin","food":"peanut","foodName":"Peanut","kind":"Allergy","lineIds":["{{line}}"]}]"""
            );
    }

    [Test]
    public async Task A_proposal_leaves_the_recipe_out_and_says_how_many()
    {
        using var site = Site();
        var recipes = Recipes(site);
        await recipes.Create(
            Household,
            Body<NewRecipe>(
                """{"title":"Satay","ingredientGroups":[{"lines":[{"text":"1/2 cup peanuts"}]}]}"""
            ),
            CancellationToken.None
        );
        var apple = ValueOf(
            await recipes.Create(
                Household,
                Body<NewRecipe>(
                    """{"title":"Apple pie","ingredientGroups":[{"lines":[{"text":"2 apples"}]}]}"""
                ),
                CancellationToken.None
            )
        ).Id;
        await Eaters(site)
            .SetFoods(
                Household,
                Robin,
                Body<EaterFoodsChanges>("""{"foods":[{"food":"peanut","kind":"Avoids"}]}"""),
                CancellationToken.None
            );

        var proposed = await Plans(site)
            .Propose(
                Household,
                Week,
                Body<WeekProposalRequest>("""{"days":["2026-12-16"],"today":"2026-12-15"}"""),
                CancellationToken.None
            );

        await Assert
            .That(JsonSerializer.Serialize(ValueOf(proposed), Json))
            .IsEqualTo(
                $$"""{"days":[{"day":"2026-12-16","pick":{"recipeId":"{{apple}}","title":"Apple pie","reasons":["Never cooked"]},"alternates":[]}],"leftOut":1}"""
            );
    }

    private static WebApplicationFactory<Program> Site() =>
        new BuiltSite().WithWebHostBuilder(builder =>
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IRecipeRepository>();
                services.AddSingleton<IRecipeRepository, InMemoryRecipes>();
                services.RemoveAll<IRecipePhotoRepository>();
                services.AddSingleton<
                    IRecipePhotoRepository,
                    KungFood.Testing.InMemoryRecipePhotoRepository
                >();
                services.RemoveAll<IImportRepository>();
                services.AddSingleton<IImportRepository, InMemoryImports>();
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

    private static T Controller<T>(WebApplicationFactory<Program> site, Func<IMessageBus, T> make)
        where T : ControllerBase
    {
        var http = new DefaultHttpContext
        {
            RequestServices = site.Services.CreateScope().ServiceProvider,
        };
        http.Features.Set(new CallerFeature(new Caller(Account, Household)));
        var controller = make(http.RequestServices.GetRequiredService<IMessageBus>());
        controller.ControllerContext = new ControllerContext { HttpContext = http };
        return controller;
    }

    private static LiveEatersController Eaters(WebApplicationFactory<Program> site) =>
        Controller(site, bus => new LiveEatersController(bus));

    private static LiveFoodsController Foods(WebApplicationFactory<Program> site) =>
        Controller(site, bus => new LiveFoodsController(bus));

    private static LiveRecipesController Recipes(WebApplicationFactory<Program> site) =>
        Controller(site, bus => new LiveRecipesController(bus));

    private static LiveWeekPlansController Plans(WebApplicationFactory<Program> site) =>
        Controller(site, bus => new LiveWeekPlansController(bus));

    private static T Body<T>(string json) => JsonSerializer.Deserialize<T>(json, Json)!;

    private static ProblemDetails ProblemOf<T>(ActionResult<T> result) =>
        (ProblemDetails)((ObjectResult)result.Result!).Value!;

    private static T ValueOf<T>(ActionResult<T> result) =>
        result.Result is null ? result.Value!
        : ((ObjectResult)result.Result).Value is ProblemDetails problem
            ? throw new InvalidOperationException($"{problem.Status}: {problem.Detail}")
        : (T)((ObjectResult)result.Result).Value!;

    private static int StatusOf<T>(ActionResult<T> result) =>
        result.Result is ObjectResult objectResult
            ? objectResult.StatusCode ?? StatusCodes.Status200OK
            : StatusCodes.Status200OK;

    private sealed class HouseholdOfTwo : IHouseholdRepository, IEaterRepository
    {
        private readonly List<Eater> _kept = [new(Robin, "Robin", null, [])];

        public Task<Household?> FindAsync(
            Guid householdId,
            CancellationToken cancellationToken = default
        ) =>
            Task.FromResult<Household?>(
                new Household(
                    householdId,
                    "Test",
                    [new Member(Account, "Sam", KungFood.Domain.Households.HouseholdRole.Owner)]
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
        ) => Task.FromResult<IReadOnlyList<Eater>>([.. _kept]);

        public Task<Eater?> FindAsync(
            Guid householdId,
            Guid eaterId,
            CancellationToken cancellationToken = default
        ) => Task.FromResult(_kept.FirstOrDefault(e => e.Id == eaterId));

        public Task SaveAsync(
            Guid householdId,
            Eater eater,
            CancellationToken cancellationToken = default
        )
        {
            _kept.RemoveAll(e => e.Id == eater.Id);
            _kept.Add(eater);
            return Task.CompletedTask;
        }

        public Task<bool> RemoveAsync(
            Guid householdId,
            Guid eaterId,
            CancellationToken cancellationToken = default
        ) => Task.FromResult(_kept.RemoveAll(e => e.Id == eaterId) > 0);
    }
}
