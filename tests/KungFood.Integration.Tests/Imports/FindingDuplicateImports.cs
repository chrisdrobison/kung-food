using System.Text;
using FluentResults;
using KungFood.Application.Imports;
using KungFood.Application.Recipes;
using KungFood.Domain.Households;
using KungFood.Domain.Imports;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.UseCases;

namespace KungFood.Integration.Tests.Imports;

public class FindingDuplicateImports
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private static readonly string[] PancakeLines =
    [
        "2 cups flour",
        "1 cup milk",
        "2 eggs",
        "2 tbsp butter",
        "1 tbsp sugar",
    ];

    private static readonly string[] PancakeFoods = ["flour", "milk", "eggs", "butter", "sugar"];

    private static string CreatePancakePage(string title = "Buttermilk Pancakes") =>
        RecipePageHtml.BuildRecipePage(title, PancakeLines, ["Whisk.", "Fry."]);

    private async Task<Import> ImportAsync(
        Caller who,
        Uri requested,
        Uri? final = null,
        string? title = null
    )
    {
        App.Pages.Serve(
            requested,
            new FetchedPage(
                Encoding.UTF8.GetBytes(
                    title is null ? CreatePancakePage() : CreatePancakePage(title)
                ),
                final ?? requested,
                "text/html"
            )
        );
        var started = await ImportScenes.StartImportAsync(App, who, requested);
        return await ImportScenes.WaitUntilSettledAsync(App, who, started.Id);
    }

    private static CreateRecipe CreateReviewedRecipe(
        Caller who,
        string title,
        IEnumerable<string> foods,
        Guid? importId = null
    ) =>
        new(
            who,
            title,
            [
                new IngredientGroupInput(
                    null,
                    [
                        .. foods.Select(food => new IngredientLineInput(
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
            [new StepGroupInput(null, [new("Whisk.")])],
            importId
        );

    private async Task<Recipe> SaveAsync(
        Caller who,
        string title,
        IEnumerable<string> foods,
        Guid? importId = null
    ) => (await App.Send<Result<Recipe>>(CreateReviewedRecipe(who, title, foods, importId))).Value;

    [Test]
    public async Task A_recipe_the_household_has_never_seen_is_reported_as_no_duplicate()
    {
        var sam = await App.CreateHouseholdAsync();
        await SaveAsync(sam, "Chili", ["beans", "onion", "garlic", "cumin"]);

        var import = await ImportAsync(sam, App.Pages.CreateUrl("pancakes"));

        await Assert.That(import.Status).IsEqualTo(ImportStatus.Drafted);
        await Assert.That(import.Draft!.Duplicates).IsEmpty();
    }

    [Test]
    public async Task A_page_already_saved_from_the_same_address_is_a_same_source_duplicate_whatever_the_tracking_or_host_spelling()
    {
        var sam = await App.CreateHouseholdAsync();
        var pancakes = App.Pages.CreateUrl("pancakes");
        var first = await ImportAsync(sam, pancakes);
        var saved = await SaveAsync(sam, "Our pancakes", PancakeFoods, first.Id);

        var again = await ImportAsync(
            sam,
            new Uri(
                $"http://www.Recipes.example{pancakes.AbsolutePath}/?utm_source=news&fbclid=abc#top"
            ),
            title: "A different title"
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
        var sam = await App.CreateHouseholdAsync();
        var pancakes = App.Pages.CreateUrl("pancakes");
        var first = await ImportAsync(sam, pancakes);
        var saved = await SaveAsync(sam, "Pancakes", PancakeFoods, first.Id);

        var again = await ImportAsync(
            sam,
            App.Pages.CreateUrl("p1"),
            final: pancakes,
            title: "Something else"
        );

        await Assert.That(again.Draft!.Duplicates.Single().RecipeId).IsEqualTo(saved.Id);
        await Assert
            .That(again.Draft.Duplicates.Single().Reason)
            .IsEqualTo(DuplicateReason.SameSource);
    }

    [Test]
    public async Task The_address_the_member_gave_is_compared_even_when_the_page_ended_up_elsewhere()
    {
        var sam = await App.CreateHouseholdAsync();
        var pancakes = App.Pages.CreateUrl("pancakes");
        var first = await ImportAsync(sam, pancakes);
        var saved = await SaveAsync(sam, "Pancakes", PancakeFoods, first.Id);

        var again = await ImportAsync(
            sam,
            pancakes,
            final: App.Pages.CreateUrl("moved"),
            title: "Something else"
        );

        await Assert.That(again.Draft!.Duplicates.Single().RecipeId).IsEqualTo(saved.Id);
    }

    [Test]
    public async Task A_recipe_with_nearly_the_same_title_and_foods_is_a_similar_content_duplicate()
    {
        var sam = await App.CreateHouseholdAsync();
        var mine = await SaveAsync(
            sam,
            "The Best Buttermilk Pancakes Recipe",
            [.. PancakeFoods, "salt"]
        );

        var import = await ImportAsync(sam, App.Pages.CreateUrl("pancakes"));

        await Assert
            .That(import.Draft!.Duplicates)
            .IsEquivalentTo([
                new ImportDuplicate(mine.Id, mine.Title, DuplicateReason.SimilarContent),
            ]);
    }

    [Test]
    public async Task The_same_title_with_different_ingredients_is_not_a_duplicate()
    {
        var sam = await App.CreateHouseholdAsync();
        await SaveAsync(sam, "Buttermilk Pancakes", ["oats", "banana", "cinnamon", "milk"]);

        var import = await ImportAsync(sam, App.Pages.CreateUrl("pancakes"));

        await Assert.That(import.Draft!.Duplicates).IsEmpty();
    }

    [Test]
    public async Task The_same_ingredients_under_a_different_dish_title_is_not_a_duplicate()
    {
        var sam = await App.CreateHouseholdAsync();
        await SaveAsync(sam, "Crepes", PancakeFoods);

        var import = await ImportAsync(sam, App.Pages.CreateUrl("pancakes"));

        await Assert.That(import.Draft!.Duplicates).IsEmpty();
    }

    [Test]
    public async Task A_recipe_of_another_household_is_never_reported()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        var pancakes = App.Pages.CreateUrl("pancakes");
        var first = await ImportAsync(alex, pancakes);
        await SaveAsync(alex, "Buttermilk Pancakes", PancakeFoods, first.Id);

        var import = await ImportAsync(sam, pancakes);

        await Assert.That(import.Draft!.Duplicates).IsEmpty();
    }

    [Test]
    public async Task Duplicates_come_strongest_first_and_at_most_five_are_kept()
    {
        var sam = await App.CreateHouseholdAsync();
        var pancakes = App.Pages.CreateUrl("pancakes");
        for (var i = 0; i < 4; i++)
            await SaveAsync(sam, "Buttermilk Pancakes", [.. PancakeFoods, $"extra{i}"]);
        var exact = await SaveAsync(sam, "Buttermilk Pancakes", PancakeFoods);
        var first = await ImportAsync(sam, pancakes);
        var sameSource = await SaveAsync(sam, "Other name", ["rice", "beans", "salt"], first.Id);

        var import = await ImportAsync(sam, pancakes);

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
        var sam = await App.CreateHouseholdAsync();
        var pancakes = App.Pages.CreateUrl("pancakes");
        var first = await ImportAsync(sam, pancakes);
        await SaveAsync(sam, "Pancakes", PancakeFoods, first.Id);
        var again = await ImportAsync(sam, pancakes);
        await Assert.That(again.Draft!.Duplicates).IsNotEmpty();

        var second = await App.Send<Result<Recipe>>(
            CreateReviewedRecipe(sam, "Pancakes again", PancakeFoods, again.Id)
        );

        await Assert.That(second.IsSuccess).IsTrue();
        await Assert.That(second.Value.Provenance!.ImportId).IsEqualTo(again.Id);
        await Assert.That(second.Value.Provenance.SourceUrl).IsEqualTo(pancakes);
        var listed = (
            await App.Send<Result<IReadOnlyList<RecipeListing>>>(new ListRecipes(sam))
        ).Value;
        await Assert.That(listed.Count).IsEqualTo(2);
    }

    [Test]
    public async Task A_recipe_that_was_deleted_is_not_reported_by_a_later_import()
    {
        var sam = await App.CreateHouseholdAsync();
        var pancakes = App.Pages.CreateUrl("pancakes");
        var first = await ImportAsync(sam, pancakes);
        var saved = await SaveAsync(sam, "Pancakes", PancakeFoods, first.Id);
        await App.Send<Result>(new DeleteRecipe(sam, saved.Id));

        var again = await ImportAsync(sam, pancakes);

        await Assert.That(again.Draft!.Duplicates).IsEmpty();
    }

    [Test]
    public async Task The_duplicates_are_kept_with_the_draft_and_drafting_again_checks_the_library_as_it_is_now()
    {
        var sam = await App.CreateHouseholdAsync();
        var pancakes = App.Pages.CreateUrl("pancakes");
        var first = await ImportAsync(sam, pancakes);
        var saved = await SaveAsync(sam, "Pancakes", PancakeFoods, first.Id);
        var again = await ImportAsync(sam, pancakes);
        await App.Send<Result>(new DeleteRecipe(sam, saved.Id));

        var read = await ImportScenes.ReadAsync(App, sam, again.Id);
        await Assert.That(read.Draft!.Duplicates.Single().RecipeId).IsEqualTo(saved.Id);

        await App.Send(new BuildImportDraft(sam, again.Id));

        await Assert
            .That((await ImportScenes.ReadAsync(App, sam, again.Id)).Draft!.Duplicates)
            .IsEmpty();
    }

    [Test]
    public async Task An_import_never_fails_or_waits_for_a_confirmation_because_of_a_duplicate()
    {
        var sam = await App.CreateHouseholdAsync();
        await SaveAsync(sam, "Buttermilk Pancakes", PancakeFoods);

        var import = await ImportAsync(sam, App.Pages.CreateUrl("pancakes"));

        await Assert.That(import.Status).IsEqualTo(ImportStatus.Drafted);
        await Assert.That(import.Failure).IsNull();
        await Assert.That(import.Draft!.Duplicates).IsNotEmpty();
    }
}
