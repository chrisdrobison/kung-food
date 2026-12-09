using FluentResults;
using KungFood.Application.Imports;
using KungFood.Application.Recipes;
using KungFood.Domain.Households;
using KungFood.Domain.Imports;
using KungFood.Domain.Recipes;
using KungFood.Specs.Eaters;

namespace KungFood.Specs.Imports;

public class FindingDuplicateImports
{
    private static readonly string[] PancakeLines =
    [
        "2 cups flour",
        "1 cup milk",
        "2 eggs",
        "2 tbsp butter",
        "1 tbsp sugar",
    ];

    private static readonly string[] PancakeFoods = ["flour", "milk", "eggs", "butter", "sugar"];

    private static readonly Uri Pancakes = new("https://recipes.example/pancakes");

    private static ExtractedRecipe PancakePage(string title = "Buttermilk Pancakes") =>
        new()
        {
            Title = title,
            Ingredients = [.. PancakeLines],
            StepSections = [new(null, ["Whisk.", "Fry."])],
            Method = ExtractedMethod.JsonLd,
        };

    private static async Task<Import> ImportAsync(
        SpecSystem system,
        SignedUpAccount who,
        Uri requested,
        Uri? final = null,
        ExtractedRecipe? recipe = null
    )
    {
        var page = ImportsSystem.PageOf("<html>Pancakes</html>", final ?? requested);
        system.Fake<FakePageFetcher>().Serve(requested, page);
        system.Fake<FakeRecipePageReader>().Serve(page.FinalUrl, recipe ?? PancakePage());
        var started = await ImportsSystem.StartedAsync(system, who.Caller, requested);
        return await ImportsSystem.SettledAsync(system, who.Caller, started.Id);
    }

    private static CreateRecipe Reviewed(
        SignedUpAccount who,
        string title,
        IEnumerable<string> foods,
        Guid? importId = null
    ) =>
        new(
            who.Caller,
            title,
            [
                new IngredientGroupDraft(
                    null,
                    [
                        .. foods.Select(food => new IngredientLineDraft(
                            $"1 {food}",
                            1,
                            1,
                            null,
                            food,
                            null
                        )),
                    ]
                ),
            ],
            [new StepGroupDraft(null, [new("Whisk.")])],
            importId
        );

    private static async Task<Recipe> SaveAsync(
        SpecSystem system,
        SignedUpAccount who,
        string title,
        IEnumerable<string> foods,
        Guid? importId = null
    ) => (await system.Send<Result<Recipe>>(Reviewed(who, title, foods, importId))).Value;

    private static async Task<Import> ReadAsync(SpecSystem system, SignedUpAccount who, Guid id) =>
        (await system.Send<Result<Import>>(new GetImport(who.Caller, id))).Value;

    [Test]
    public async Task A_recipe_the_household_has_never_seen_is_reported_as_no_duplicate()
    {
        await using var system = await ImportsSystem.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        await SaveAsync(system, sam, "Chili", ["beans", "onion", "garlic", "cumin"]);

        var import = await ImportAsync(system, sam, Pancakes);

        await Assert.That(import.Status).IsEqualTo(ImportStatus.Drafted);
        await Assert.That(import.Draft!.Duplicates).IsEmpty();
    }

    [Test]
    public async Task A_page_already_saved_from_the_same_address_is_a_same_source_duplicate_whatever_the_tracking_or_host_spelling()
    {
        await using var system = await ImportsSystem.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var first = await ImportAsync(system, sam, Pancakes);
        var saved = await SaveAsync(system, sam, "Our pancakes", PancakeFoods, first.Id);

        var again = await ImportAsync(
            system,
            sam,
            new Uri("http://www.Recipes.example/pancakes/?utm_source=news&fbclid=abc#top"),
            recipe: PancakePage("A different title")
        );

        await Assert
            .That(again.Draft!.Duplicates)
            .IsEquivalentTo([
                new ImportDuplicate(saved.Id, "Our pancakes", DuplicateReason.SameSource),
            ]);
    }

    [Test]
    public async Task The_address_the_page_ended_up_at_after_redirects_is_compared_too()
    {
        await using var system = await ImportsSystem.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var first = await ImportAsync(system, sam, Pancakes);
        var saved = await SaveAsync(system, sam, "Pancakes", PancakeFoods, first.Id);

        var again = await ImportAsync(
            system,
            sam,
            new Uri("https://short.example/p1"),
            final: Pancakes,
            recipe: PancakePage("Something else")
        );

        await Assert.That(again.Draft!.Duplicates.Single().RecipeId).IsEqualTo(saved.Id);
        await Assert
            .That(again.Draft.Duplicates.Single().Reason)
            .IsEqualTo(DuplicateReason.SameSource);
    }

    [Test]
    public async Task The_address_the_member_gave_is_compared_even_when_the_page_ended_up_elsewhere()
    {
        await using var system = await ImportsSystem.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var first = await ImportAsync(system, sam, Pancakes);
        var saved = await SaveAsync(system, sam, "Pancakes", PancakeFoods, first.Id);

        var again = await ImportAsync(
            system,
            sam,
            Pancakes,
            final: new Uri("https://recipes.example/moved"),
            recipe: PancakePage("Something else")
        );

        await Assert.That(again.Draft!.Duplicates.Single().RecipeId).IsEqualTo(saved.Id);
    }

    [Test]
    public async Task A_recipe_with_nearly_the_same_title_and_foods_is_a_similar_content_duplicate()
    {
        await using var system = await ImportsSystem.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var mine = await SaveAsync(
            system,
            sam,
            "The Best Buttermilk Pancakes Recipe",
            [.. PancakeFoods, "salt"]
        );

        var import = await ImportAsync(system, sam, Pancakes);

        await Assert
            .That(import.Draft!.Duplicates)
            .IsEquivalentTo([
                new ImportDuplicate(mine.Id, mine.Title, DuplicateReason.SimilarContent),
            ]);
    }

    [Test]
    public async Task The_same_title_with_different_ingredients_is_not_a_duplicate()
    {
        await using var system = await ImportsSystem.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        await SaveAsync(system, sam, "Buttermilk Pancakes", ["oats", "banana", "cinnamon", "milk"]);

        var import = await ImportAsync(system, sam, Pancakes);

        await Assert.That(import.Draft!.Duplicates).IsEmpty();
    }

    [Test]
    public async Task The_same_ingredients_under_a_different_dish_title_is_not_a_duplicate()
    {
        await using var system = await ImportsSystem.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        await SaveAsync(system, sam, "Crepes", PancakeFoods);

        var import = await ImportAsync(system, sam, Pancakes);

        await Assert.That(import.Draft!.Duplicates).IsEmpty();
    }

    [Test]
    public async Task A_recipe_of_another_household_is_never_reported()
    {
        await using var system = await ImportsSystem.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");
        var first = await ImportAsync(system, alex, Pancakes);
        await SaveAsync(system, alex, "Buttermilk Pancakes", PancakeFoods, first.Id);

        var import = await ImportAsync(system, sam, Pancakes);

        await Assert.That(import.Draft!.Duplicates).IsEmpty();
    }

    [Test]
    public async Task Duplicates_come_strongest_first_and_at_most_five_are_kept()
    {
        await using var system = await ImportsSystem.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        for (var i = 0; i < 4; i++)
            await SaveAsync(system, sam, "Buttermilk Pancakes", [.. PancakeFoods, $"extra{i}"]);
        var exact = await SaveAsync(system, sam, "Buttermilk Pancakes", PancakeFoods);
        var first = await ImportAsync(system, sam, Pancakes);
        var sameSource = await SaveAsync(
            system,
            sam,
            "Other name",
            ["rice", "beans", "salt"],
            first.Id
        );

        var import = await ImportAsync(system, sam, Pancakes, recipe: PancakePage());

        var duplicates = import.Draft!.Duplicates;
        await Assert.That(duplicates.Count).IsEqualTo(DuplicateCheck.MaxReported);
        await Assert.That(duplicates[0].RecipeId).IsEqualTo(sameSource.Id);
        await Assert.That(duplicates[0].Reason).IsEqualTo(DuplicateReason.SameSource);
        await Assert.That(duplicates[1].RecipeId).IsEqualTo(exact.Id);
        await Assert
            .That(duplicates.Skip(1).Select(d => d.Reason))
            .All()
            .Satisfy(reason => reason.IsEqualTo(DuplicateReason.SimilarContent));
    }

    [Test]
    public async Task The_member_can_save_anyway_and_the_second_recipe_records_where_it_came_from()
    {
        await using var system = await ImportsSystem.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var first = await ImportAsync(system, sam, Pancakes);
        await SaveAsync(system, sam, "Pancakes", PancakeFoods, first.Id);
        var again = await ImportAsync(system, sam, Pancakes);
        await Assert.That(again.Draft!.Duplicates).IsNotEmpty();

        var second = await system.Send<Result<Recipe>>(
            Reviewed(sam, "Pancakes again", PancakeFoods, again.Id)
        );

        await Assert.That(second.IsSuccess).IsTrue();
        await Assert.That(second.Value.Provenance!.ImportId).IsEqualTo(again.Id);
        await Assert.That(second.Value.Provenance.SourceUrl).IsEqualTo(Pancakes);
        var listed = (
            await system.Send<Result<IReadOnlyList<RecipeListing>>>(new ListRecipes(sam.Caller))
        ).Value;
        await Assert.That(listed.Count).IsEqualTo(2);
    }

    [Test]
    public async Task A_recipe_that_was_deleted_is_not_reported_by_a_later_import()
    {
        await using var system = await ImportsSystem.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var first = await ImportAsync(system, sam, Pancakes);
        var saved = await SaveAsync(system, sam, "Pancakes", PancakeFoods, first.Id);
        await system.Send<Result>(new DeleteRecipe(sam.Caller, saved.Id));

        var again = await ImportAsync(system, sam, Pancakes);

        await Assert.That(again.Draft!.Duplicates).IsEmpty();
    }

    [Test]
    public async Task The_duplicates_are_kept_with_the_draft_and_drafting_again_checks_the_library_as_it_is_now()
    {
        await using var system = await ImportsSystem.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var first = await ImportAsync(system, sam, Pancakes);
        var saved = await SaveAsync(system, sam, "Pancakes", PancakeFoods, first.Id);
        var again = await ImportAsync(system, sam, Pancakes);
        await system.Send<Result>(new DeleteRecipe(sam.Caller, saved.Id));

        var read = await ReadAsync(system, sam, again.Id);
        await Assert.That(read.Draft!.Duplicates.Single().RecipeId).IsEqualTo(saved.Id);

        await system.Send(new DraftImport(sam.Caller, again.Id));

        await Assert.That((await ReadAsync(system, sam, again.Id)).Draft!.Duplicates).IsEmpty();
    }

    [Test]
    public async Task An_import_never_fails_or_waits_for_a_confirmation_because_of_a_duplicate()
    {
        await using var system = await ImportsSystem.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        await SaveAsync(system, sam, "Buttermilk Pancakes", PancakeFoods);

        var import = await ImportAsync(system, sam, Pancakes);

        await Assert.That(import.Status).IsEqualTo(ImportStatus.Drafted);
        await Assert.That(import.Failure).IsNull();
        await Assert.That(import.Draft!.Duplicates).IsNotEmpty();
    }
}
