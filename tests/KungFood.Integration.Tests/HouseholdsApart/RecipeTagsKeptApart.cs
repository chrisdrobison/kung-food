using KungFood.Domain.Recipes;
using KungFood.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace KungFood.Integration.Tests.HouseholdsApart;

/// <summary>Tag list, filter and search stay within one household.</summary>
public class RecipeTagsKeptApart
{
    private static readonly DateTimeOffset Day = new(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);

    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task Tags_read_back_as_typed_in_order_and_through_versions()
    {
        await using var opened = await Open();
        var (recipes, home, account) = (opened.Recipes, opened.Household, opened.Account);
        var chili = CreateSampleRecipe("Chili", "Weeknight", "Crème Brûlée", "spicy");
        await recipes.AddAsync(home, chili, account);
        await recipes.ReplaceAsync(
            home,
            chili with
            {
                Version = 2,
                UpdatedAt = Day.AddMinutes(1),
                Tags = ["spicy"],
            },
            1,
            account
        );

        var read = await recipes.FindAsync(home, chili.Id);
        var first = await recipes.FindVersionAsync(home, chili.Id, 1);
        var second = await recipes.FindVersionAsync(home, chili.Id, 2);

        await Assert.That(string.Join("|", read!.Tags)).IsEqualTo("spicy");
        await Assert.That(string.Join("|", first!.Tags)).IsEqualTo("Weeknight|Crème Brûlée|spicy");
        await Assert.That(string.Join("|", second!.Tags)).IsEqualTo("spicy");
    }

    [Test]
    public async Task A_recipe_without_tags_has_none_and_the_columns_default_to_empty()
    {
        await using var opened = await Open();
        var (recipes, home, account) = (opened.Recipes, opened.Household, opened.Account);
        var plain = CreateSampleRecipe("Toast");
        await recipes.AddAsync(home, plain, account);

        await using var admin = await Databases.Open(System, Databases.AdminResource);
        var defaults = await Databases.QueryScalarAsync<string>(
            admin,
            """
            SELECT string_agg(column_default, ',' ORDER BY column_name) FROM information_schema.columns
            WHERE table_name = 'Recipes' AND column_name IN ('Tags', 'TagKeys')
            """
        );

        await Assert.That((await recipes.FindAsync(home, plain.Id))!.Tags).IsEmpty();
        await Assert.That(defaults).IsEqualTo("'{}'::text[],'{}'::text[]");
        await Assert.That(await recipes.ListTagsAsync(home)).IsEmpty();
    }

    [Test]
    public async Task The_filter_matches_by_key_ignoring_case_and_accents_and_needs_every_key()
    {
        await using var opened = await Open();
        var (recipes, home, account) = (opened.Recipes, opened.Household, opened.Account);
        var chili = CreateSampleRecipe("Chili", "Weeknight", "Vegetarian");
        var creme = CreateSampleRecipe("Creme caramel", "Crème");
        await recipes.AddAsync(home, chili, account);
        await recipes.AddAsync(home, creme, account);
        await recipes.AddAsync(home, CreateSampleRecipe("Toast"), account);

        var one = await recipes.ListAsync(home, [TagKey.BuildTagKey("WEEKNIGHT")]);
        var accent = await recipes.ListAsync(home, [TagKey.BuildTagKey("creme")]);
        var both = await recipes.ListAsync(
            home,
            [TagKey.BuildTagKey("weeknight"), TagKey.BuildTagKey("vegetarian")]
        );
        var neither = await recipes.ListAsync(
            home,
            [TagKey.BuildTagKey("weeknight"), TagKey.BuildTagKey("crème")]
        );
        var all = await recipes.ListAsync(home);

        await Assert.That(one.Select(r => r.Id)).IsEquivalentTo([chili.Id]);
        await Assert.That(accent.Select(r => r.Id)).IsEquivalentTo([creme.Id]);
        await Assert.That(both.Select(r => r.Id)).IsEquivalentTo([chili.Id]);
        await Assert.That(neither).IsEmpty();
        await Assert.That(all.Count).IsEqualTo(3);
        await Assert.That(string.Join("|", one[0].Tags!)).IsEqualTo("Weeknight|Vegetarian");
    }

    [Test]
    public async Task The_tag_list_counts_each_key_once_and_shows_the_newest_recipe_s_spelling()
    {
        await using var opened = await Open();
        var (recipes, home, account) = (opened.Recipes, opened.Household, opened.Account);
        await recipes.AddAsync(
            home,
            CreateSampleRecipe("Old", "vegetarian", "Weeknight") with
            {
                CreatedAt = Day,
            },
            account
        );
        await recipes.AddAsync(
            home,
            CreateSampleRecipe("Newer", "Vegetarian", "freezes well") with
            {
                CreatedAt = Day.AddDays(1),
            },
            account
        );
        await recipes.AddAsync(
            home,
            CreateSampleRecipe("Newest", "VEGETARIAN") with
            {
                CreatedAt = Day.AddDays(2),
            },
            account
        );

        var tags = await recipes.ListTagsAsync(home);

        await Assert
            .That(string.Join(", ", tags.Select(t => $"{t.Label} {t.Count}")))
            .IsEqualTo("VEGETARIAN 3, freezes well 1, Weeknight 1");
    }

    [Test]
    public async Task A_misspelled_tag_finds_the_recipe_and_names_the_tag()
    {
        await using var opened = await Open();
        var (recipes, home, account) = (opened.Recipes, opened.Household, opened.Account);
        var soup = CreateSampleRecipe("Barley Soup", "freezes well");
        await recipes.AddAsync(home, soup, account);
        await recipes.AddAsync(home, CreateSampleRecipe("Pancakes", "breakfast"), account);

        var exact = await recipes.SearchAsync(home, "freezes", 50);
        var typo = await recipes.SearchAsync(home, "freezs", 50);

        await Assert.That(exact.Select(r => r.Id)).IsEquivalentTo([soup.Id]);
        await Assert.That(typo.Select(r => r.Id)).IsEquivalentTo([soup.Id]);
        await Assert
            .That(typo[0].Match)
            .IsEqualTo(new RecipeMatch(RecipeMatchKind.Tag, "freezes well"));
        await Assert.That(string.Join("|", typo[0].Tags!)).IsEqualTo("freezes well");
    }

    [Test]
    public async Task A_tag_match_is_named_before_an_ingredient_match_and_after_a_title_match()
    {
        await using var opened = await Open();
        var (recipes, home, account) = (opened.Recipes, opened.Household, opened.Account);
        var both = CreateSampleRecipe("Soup", "lentils") with
        {
            IngredientGroups =
            [
                new IngredientGroup(
                    Guid.NewGuid(),
                    null,
                    [new IngredientLine(Guid.NewGuid(), "1 cup lentils", null, null, null)]
                ),
            ],
        };
        var titled = CreateSampleRecipe("Lentil Stew", "lentils");
        await recipes.AddAsync(home, both, account);
        await recipes.AddAsync(home, titled, account);

        var found = await recipes.SearchAsync(home, "lentil", 50);

        await Assert
            .That(found.ToDictionary(r => r.Id, r => r.Match?.Kind))
            .IsEquivalentTo(
                new Dictionary<Guid, RecipeMatchKind?>
                {
                    [both.Id] = RecipeMatchKind.Tag,
                    [titled.Id] = null,
                }
            );
    }

    [Test]
    public async Task A_filter_with_a_search_searches_only_the_filtered_recipes()
    {
        await using var opened = await Open();
        var (recipes, home, account) = (opened.Recipes, opened.Household, opened.Account);
        var chili = CreateSampleRecipe("Lentil Chili", "weeknight");
        await recipes.AddAsync(home, chili, account);
        await recipes.AddAsync(home, CreateSampleRecipe("Lentil Stew", "weekend"), account);
        await recipes.AddAsync(home, CreateSampleRecipe("Weeknight Pasta", "weeknight"), account);

        var found = await recipes.SearchAsync(
            home,
            "lentil",
            50,
            [TagKey.BuildTagKey("Weeknight")]
        );

        await Assert.That(found.Select(r => r.Id)).IsEquivalentTo([chili.Id]);
    }

    [Test]
    public async Task Another_households_recipes_tags_and_matches_never_appear()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var recipes = scope.ServiceProvider.GetRequiredService<IRecipeRepository>();
        var mine = CreateSampleRecipe("Lentil Soup", "weeknight");
        var theirs = CreateSampleRecipe("Lentil Stew", "weeknight", "secret");
        await recipes.AddAsync(seeded.HouseholdA, mine, seeded.AccountA);
        await recipes.AddAsync(seeded.HouseholdB, theirs, seeded.AccountB);

        var listedByA = await recipes.ListAsync(
            seeded.HouseholdA,
            [TagKey.BuildTagKey("weeknight")]
        );
        var secretForA = await recipes.ListAsync(seeded.HouseholdA, [TagKey.BuildTagKey("secret")]);
        var searchedByA = await recipes.SearchAsync(seeded.HouseholdA, "secret", 50);
        var tagsOfA = await recipes.ListTagsAsync(seeded.HouseholdA);
        var tagsOfB = await recipes.ListTagsAsync(seeded.HouseholdB);

        await Assert.That(listedByA.Select(r => r.Id)).IsEquivalentTo([mine.Id]);
        await Assert.That(secretForA).IsEmpty();
        await Assert.That(searchedByA).IsEmpty();
        await Assert
            .That(string.Join(", ", tagsOfA.Select(t => $"{t.Label} {t.Count}")))
            .IsEqualTo("weeknight 1");
        await Assert
            .That(string.Join(", ", tagsOfB.Select(t => $"{t.Label} {t.Count}")))
            .IsEqualTo("secret 1, weeknight 1");
    }

    [Test]
    public async Task A_deleted_recipe_leaves_the_tag_list()
    {
        await using var opened = await Open();
        var (recipes, home, account) = (opened.Recipes, opened.Household, opened.Account);
        var chili = CreateSampleRecipe("Chili", "weeknight");
        await recipes.AddAsync(home, chili, account);

        await recipes.RemoveAsync(home, chili.Id);

        await Assert.That(await recipes.ListTagsAsync(home)).IsEmpty();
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

    private static Recipe CreateSampleRecipe(string title, params string[] tags) =>
        new(
            Guid.NewGuid(),
            title,
            [new IngredientGroup(Guid.NewGuid(), null, [])],
            [new StepGroup(Guid.NewGuid(), null, [new Step(Guid.NewGuid(), "Stir.")])],
            Day,
            Day,
            1
        )
        {
            Tags = tags,
        };
}
