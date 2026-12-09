using KungFood.Domain.Recipes;
using KungFood.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace KungFood.Integration.Tests.RowLevelSecurity;

// The search runs as the application role, so row-level security applies to the search document and to every table it reads.
public class RecipeSearchUnderRowLevelSecurity
{
    private static readonly DateTimeOffset Day = new(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);

    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task A_misspelled_ingredient_finds_the_recipe_and_names_the_line()
    {
        await using var opened = await Open();
        var (recipes, home, account) = (opened.Recipes, opened.Household, opened.Account);
        var soup = Sample("Barley Soup", ["1 cup pearl barley", "2 cups red lentils"]);
        await recipes.AddAsync(home, soup, account);
        await recipes.AddAsync(home, Sample("Pancakes", ["2 eggs"]), account);

        var found = await recipes.SearchAsync(home, "lentl", 50);

        await Assert.That(found.Select(r => r.Id)).IsEquivalentTo([soup.Id]);
        await Assert
            .That(found[0].Match)
            .IsEqualTo(new RecipeMatch(RecipeMatchKind.Ingredient, "2 cups red lentils"));
    }

    [Test]
    public async Task A_missing_accent_still_finds_it()
    {
        await using var opened = await Open();
        var (recipes, home, account) = (opened.Recipes, opened.Household, opened.Account);
        var salsa = Sample("Salsa", ["2 jalapeño peppers"]);
        await recipes.AddAsync(home, salsa, account);

        await Assert
            .That((await recipes.SearchAsync(home, "jalapeno", 50)).Select(r => r.Id))
            .IsEquivalentTo([salsa.Id]);
        await Assert
            .That((await recipes.SearchAsync(home, "JALAPEÑO", 50)).Select(r => r.Id))
            .IsEquivalentTo([salsa.Id]);
    }

    [Test]
    public async Task Another_form_of_a_word_finds_it()
    {
        await using var opened = await Open();
        var (recipes, home, account) = (opened.Recipes, opened.Household, opened.Account);
        var sauce = Sample("Sauce", ["1 ripe tomato"]);
        await recipes.AddAsync(home, sauce, account);

        var found = await recipes.SearchAsync(home, "tomatoes", 50);

        await Assert.That(found.Select(r => r.Id)).IsEquivalentTo([sauce.Id]);
        await Assert.That(found[0].Match!.Text).IsEqualTo("1 ripe tomato");
    }

    [Test]
    public async Task A_title_match_comes_before_an_ingredient_only_match_even_when_the_other_is_newer()
    {
        await using var opened = await Open();
        var (recipes, home, account) = (opened.Recipes, opened.Household, opened.Account);
        var stew = Sample("Smoky Lentil Stew", ["1 onion"]) with { CreatedAt = Day };
        var soup = Sample("Barley Soup", ["2 cups red lentils"]) with
        {
            CreatedAt = Day.AddDays(1),
        };
        await recipes.AddAsync(home, soup, account);
        await recipes.AddAsync(home, stew, account);

        var found = await recipes.SearchAsync(home, "lentil", 50);

        await Assert
            .That(string.Join(", ", found.Select(r => r.Id)))
            .IsEqualTo($"{stew.Id}, {soup.Id}");
        await Assert.That(found[0].Match).IsNull();
        await Assert.That(found[1].Match!.Kind).IsEqualTo(RecipeMatchKind.Ingredient);
    }

    [Test]
    public async Task A_note_and_a_step_are_found_and_named()
    {
        await using var opened = await Open();
        var (recipes, home, account) = (opened.Recipes, opened.Household, opened.Account);
        var chili = Sample("Chili", [], ["Simmer for an hour."]) with { Notes = ["Freezes well."] };
        await recipes.AddAsync(home, chili, account);

        var byNote = await recipes.SearchAsync(home, "freezes", 50);
        var byStep = await recipes.SearchAsync(home, "simmering", 50);

        await Assert
            .That(byNote[0].Match)
            .IsEqualTo(new RecipeMatch(RecipeMatchKind.Note, "Freezes well."));
        await Assert
            .That(byStep[0].Match)
            .IsEqualTo(new RecipeMatch(RecipeMatchKind.Step, "Simmer for an hour."));
    }

    [Test]
    [Arguments("\"")]
    [Arguments("\"\"\"")]
    [Arguments("-")]
    [Arguments("!!! ???")]
    [Arguments("( ) : * & |")]
    [Arguments("'; DROP TABLE \"Recipes\"; --")]
    [Arguments("the")]
    public async Task A_query_of_punctuation_or_quotes_does_not_error(string text)
    {
        await using var opened = await Open();
        var (recipes, home, account) = (opened.Recipes, opened.Household, opened.Account);
        await recipes.AddAsync(home, Sample("Soup", ["1 onion"]), account);

        var found = await recipes.SearchAsync(home, text, 50);

        await Assert.That(found).IsNotNull();
    }

    [Test]
    public async Task A_quoted_phrase_and_a_minus_work_as_in_a_web_search()
    {
        await using var opened = await Open();
        var (recipes, home, account) = (opened.Recipes, opened.Household, opened.Account);
        var red = Sample("Red Lentil Soup", ["1 cup red lentils"]);
        var green = Sample("Green Lentil Soup", ["1 cup green lentils"]);
        await recipes.AddAsync(home, red, account);
        await recipes.AddAsync(home, green, account);

        var phrase = await recipes.SearchAsync(home, "\"red lentil\"", 50);
        var without = await recipes.SearchAsync(home, "lentil -green", 50);

        await Assert.That(phrase.Select(r => r.Id)).IsEquivalentTo([red.Id]);
        await Assert.That(without.Select(r => r.Id)).IsEquivalentTo([red.Id]);
    }

    [Test]
    public async Task The_result_is_cut_to_the_limit()
    {
        await using var opened = await Open();
        var (recipes, home, account) = (opened.Recipes, opened.Household, opened.Account);
        for (var i = 0; i < 5; i++)
            await recipes.AddAsync(home, Sample($"Lentil soup {i}", []), account);

        await Assert.That(await recipes.SearchAsync(home, "lentil", 3)).Count().IsEqualTo(3);
    }

    [Test]
    public async Task Another_households_matching_recipe_is_never_returned()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var recipes = scope.ServiceProvider.GetRequiredService<IRecipeRepository>();
        var mine = Sample("Lentil Soup", ["1 cup lentils"]);
        var theirs = Sample("Lentil Stew", ["2 cups lentils"]);
        await recipes.AddAsync(seeded.HouseholdA, mine, seeded.AccountA);
        await recipes.AddAsync(seeded.HouseholdB, theirs, seeded.AccountB);

        var a = await recipes.SearchAsync(seeded.HouseholdA, "lentil", 50);
        var b = await recipes.SearchAsync(seeded.HouseholdB, "lentl", 50);

        await Assert.That(a.Select(r => r.Id)).IsEquivalentTo([mine.Id]);
        await Assert.That(b.Select(r => r.Id)).IsEquivalentTo([theirs.Id]);
    }

    [Test]
    public async Task The_search_document_cannot_be_read_without_a_household()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var recipes = scope.ServiceProvider.GetRequiredService<IRecipeRepository>();
        await recipes.AddAsync(
            seeded.HouseholdA,
            Sample("Lentil Soup", ["1 cup lentils"]),
            seeded.AccountA
        );

        await using var app = await Databases.Open(System, Databases.AppResource);
        await Assert
            .That(
                await Databases.Scalar<long>(app, """SELECT count(*) FROM "RecipeSearch" """.Trim())
            )
            .IsEqualTo(0);
    }

    [Test]
    public async Task A_changed_recipe_is_found_by_its_new_text_and_not_its_old()
    {
        await using var opened = await Open();
        var (recipes, home, account) = (opened.Recipes, opened.Household, opened.Account);
        var soup = Sample("Soup", ["1 cup lentils"], ["Boil."]);
        await recipes.AddAsync(home, soup, account);

        var replaced = await recipes.ReplaceAsync(
            home,
            soup with
            {
                Title = "Barley Soup",
                Version = 2,
                IngredientGroups =
                [
                    new IngredientGroup(
                        soup.IngredientGroups[0].Id,
                        null,
                        [new IngredientLine(Guid.NewGuid(), "1 cup barley", null, null, null)]
                    ),
                ],
            },
            1,
            account
        );

        await Assert.That(replaced).IsTrue();
        await Assert.That(await recipes.SearchAsync(home, "lentils", 50)).IsEmpty();
        await Assert
            .That((await recipes.SearchAsync(home, "barley", 50)).Select(r => r.Id))
            .IsEquivalentTo([soup.Id]);
    }

    [Test]
    public async Task A_deleted_recipe_is_not_found()
    {
        await using var opened = await Open();
        var (recipes, home, account) = (opened.Recipes, opened.Household, opened.Account);
        var soup = Sample("Lentil Soup", ["1 cup lentils"]);
        await recipes.AddAsync(home, soup, account);

        await recipes.RemoveAsync(home, soup.Id);

        await Assert.That(await recipes.SearchAsync(home, "lentil", 50)).IsEmpty();
    }

    private async Task<OpenedRepository> Open()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        var services = await ApplicationHost.Build(System);
        var scope = services.CreateAsyncScope();
        return new OpenedRepository(
            services,
            scope,
            scope.ServiceProvider.GetRequiredService<IRecipeRepository>(),
            seeded.HouseholdA,
            seeded.AccountA
        );
    }

    private sealed class OpenedRepository(
        ServiceProvider services,
        AsyncServiceScope scope,
        IRecipeRepository recipes,
        Guid household,
        Guid account
    ) : IAsyncDisposable
    {
        public IRecipeRepository Recipes { get; } = recipes;

        public Guid Household { get; } = household;

        public Guid Account { get; } = account;

        public async ValueTask DisposeAsync()
        {
            await scope.DisposeAsync();
            await services.DisposeAsync();
        }
    }

    private static Recipe Sample(string title, string[] lines, string[]? steps = null) =>
        new(
            Guid.NewGuid(),
            title,
            [
                new IngredientGroup(
                    Guid.NewGuid(),
                    null,
                    [.. lines.Select(l => new IngredientLine(Guid.NewGuid(), l, null, null, null))]
                ),
            ],
            [
                new StepGroup(
                    Guid.NewGuid(),
                    null,
                    [.. (steps ?? ["Stir."]).Select(s => new Step(Guid.NewGuid(), s))]
                ),
            ],
            Day,
            Day,
            1
        );
}
