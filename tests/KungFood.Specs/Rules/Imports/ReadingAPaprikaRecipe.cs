using KungFood.Domain.Imports;
using KungFood.Kitchen;
using KungFood.Testing;

namespace KungFood.Specs.Rules.Imports;

public class ReadingAPaprikaRecipe
{
    private static PaprikaRecipe CreateRecipe(
        string name = "Lentil Soup",
        string? ingredients = "2 cups red lentils\n1 tbsp olive oil",
        string? directions = "Rinse.\n\nSimmer.",
        string? notes = null,
        string? description = null,
        string? servings = null,
        string? prep = null,
        string? cook = null,
        string? total = null,
        string? source = null,
        string? sourceUrl = null,
        string[]? categories = null,
        string? nutrition = null
    ) =>
        new(
            name,
            ingredients,
            directions,
            notes,
            description,
            servings,
            prep,
            cook,
            total,
            source,
            sourceUrl,
            categories ?? [],
            nutrition,
            null
        );

    private static ExtractedRecipe Read(PaprikaRecipe recipe) => PaprikaRecipes.ToExtracted(recipe);

    [Test]
    public async Task Each_ingredient_line_is_kept_as_written_and_goes_through_the_usual_line_parser()
    {
        var draft = ImportDraft.From(
            Read(CreateRecipe(ingredients: "2 cups red lentils\r\n\r\n  1 tbsp olive oil  \r\n"))
        )!;

        var lines = draft.IngredientGroups.Single().Lines;

        await Assert
            .That(lines.Select(l => l.Text))
            .IsEquivalentTo(["2 cups red lentils", "1 tbsp olive oil"]);
        await Assert.That(lines[0].Quantity!.Lo).IsEqualTo(new Rational(2));
        await Assert.That(lines[0].Quantity!.Unit).IsEqualTo(Unit.Cup);
        await Assert.That(lines[0].Food).IsEqualTo("red lentils");
    }

    [Test]
    public async Task Directions_are_one_step_a_paragraph_with_line_breaks_inside_a_step_made_spaces()
    {
        var steps = Read(
            CreateRecipe(directions: "Rinse the lentils\nwell.\r\n\r\nSimmer.\r\n\r\n\r\nServe.")
        ).Steps;

        await Assert.That(steps).IsEquivalentTo(["Rinse the lentils well.", "Simmer.", "Serve."]);
    }

    [Test]
    public async Task Directions_with_no_blank_line_are_one_step_a_line()
    {
        var steps = Read(CreateRecipe(directions: "Rinse.\nSimmer.\rServe.")).Steps;

        await Assert.That(steps).IsEquivalentTo(["Rinse.", "Simmer.", "Serve."]);
    }

    [Test]
    public async Task Every_kind_of_line_ending_and_control_characters_are_handled()
    {
        var recipe = Read(
            CreateRecipe(
                ingredients: "1 egg\u2028 2 cups milk\u0085salt\0\u0007",
                directions: "A\u2029\u2029B"
            )
        );

        await Assert.That(recipe.Ingredients).IsEquivalentTo(["1 egg", "2 cups milk", "salt"]);
        await Assert.That(recipe.Steps).IsEquivalentTo(["A", "B"]);
    }

    [Test]
    public async Task The_description_then_the_notes_are_notes_one_a_paragraph_then_the_source_and_the_nutrition()
    {
        var notes = Read(
            CreateRecipe(
                description: "A plain soup.",
                notes: "Keeps three days.\n\nThickens as it cools.",
                source: "Aunt Mira",
                nutrition: "210 kcal\nper serving"
            )
        ).Notes;

        await Assert
            .That(notes)
            .IsEquivalentTo([
                "A plain soup.",
                "Keeps three days.",
                "Thickens as it cools.",
                "Source: Aunt Mira",
                "Nutrition: 210 kcal per serving",
            ]);
    }

    [Test]
    public async Task Servings_is_the_yield_as_written_and_categories_are_offered_as_tags()
    {
        var draft = ImportDraft.From(
            Read(
                CreateRecipe(
                    servings: " 4 servings ",
                    categories: ["Soups", "Weeknight", "soups", "Main, Dinner"]
                )
            )
        )!;

        await Assert.That(draft.Yield).IsEqualTo("4 servings");
        await Assert
            .That(draft.SuggestedTags)
            .IsEquivalentTo(["Soups", "Weeknight", "Main", "Dinner"]);
    }

    [Test]
    [Arguments("45 min", 45)]
    [Arguments("45", 45)]
    [Arguments("1 hr 30 mins", 90)]
    [Arguments("1 hour and 15 minutes", 75)]
    [Arguments("2 Hrs", 120)]
    [Arguments("1:30", 90)]
    [Arguments("1h30m", 90)]
    [Arguments("1 day", 1440)]
    [Arguments("1.5 hours", 90)]
    public async Task A_time_in_words_or_digits_is_read(string text, int minutes)
    {
        await Assert.That(PaprikaTimes.Parse(text)).IsEqualTo(TimeSpan.FromMinutes(minutes));
    }

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("   ")]
    [Arguments("0")]
    [Arguments("overnight")]
    [Arguments("about 20 min")]
    [Arguments("20 min to chill")]
    public async Task A_time_that_is_blank_zero_or_not_a_time_is_left_out(string? text)
    {
        await Assert.That(PaprikaTimes.Parse(text)).IsNull();
    }

    [Test]
    public async Task The_three_times_come_across()
    {
        var recipe = Read(CreateRecipe(prep: "10 min", cook: "1 hr 5 min", total: "1 hr 15 min"));

        await Assert.That(recipe.PrepTime).IsEqualTo(TimeSpan.FromMinutes(10));
        await Assert.That(recipe.CookTime).IsEqualTo(TimeSpan.FromMinutes(65));
        await Assert.That(recipe.TotalTime).IsEqualTo(TimeSpan.FromMinutes(75));
    }

    [Test]
    public async Task The_source_address_is_kept_only_when_it_is_a_usable_web_address()
    {
        await Assert
            .That(
                PaprikaRecipes.ParseSourceUrl(CreateRecipe(sourceUrl: "https://example.com/soup"))
            )
            .IsEqualTo(new Uri("https://example.com/soup"));
        await Assert
            .That(PaprikaRecipes.ParseSourceUrl(CreateRecipe(sourceUrl: "javascript:alert(1)")))
            .IsNull();
        await Assert
            .That(PaprikaRecipes.ParseSourceUrl(CreateRecipe(sourceUrl: "soup.html")))
            .IsNull();
        await Assert.That(PaprikaRecipes.ParseSourceUrl(CreateRecipe(sourceUrl: " "))).IsNull();
    }

    [Test]
    public async Task A_recipe_with_only_a_name_is_a_draft_with_that_title_and_nothing_else()
    {
        var draft = ImportDraft.From(
            Read(CreateRecipe(name: "  Crème brûlée 🍮 ", ingredients: null, directions: null))
        )!;

        await Assert.That(draft.Title).IsEqualTo("Crème brûlée 🍮");
        await Assert.That(draft.IngredientGroups).IsEmpty();
        await Assert.That(draft.StepGroups).IsEmpty();
        await Assert.That(draft.Method).IsEqualTo(ExtractionSource.PaprikaFile);
        await Assert.That(draft.HasAiMarks).IsFalse();
    }

    [Test]
    public async Task A_found_recipe_counts_its_lines_and_steps_and_previews_three_ingredients()
    {
        var found = PaprikaRecipes.ToFoundRecipe(
            CreateRecipe(
                ingredients: "1 egg\n2 cups milk\n3 tbsp sugar\nsalt",
                directions: "Mix.\n\nBake."
            ),
            4
        );

        await Assert.That(found.Index).IsEqualTo(4);
        await Assert.That(found.Title).IsEqualTo("Lentil Soup");
        await Assert.That(found.IngredientLines).IsEqualTo(4);
        await Assert.That(found.Steps).IsEqualTo(2);
        await Assert.That(found.Preview).IsEquivalentTo(["1 egg", "2 cups milk", "3 tbsp sugar"]);
        await Assert
            .That(PaprikaRecipe.FromBytes(System.Text.Encoding.UTF8.GetBytes(found.Text))!.Name)
            .IsEqualTo("Lentil Soup");
    }

    [Test]
    public async Task A_recipe_survives_being_kept_as_a_snapshot_with_its_photo()
    {
        var kept = CreateRecipe(name: "Pear Tart", notes: "Cold.") with { Photo = [1, 2, 3, 255] };

        var back = PaprikaRecipe.FromBytes(kept.ToBytes())!;

        await Assert.That(back.Name).IsEqualTo("Pear Tart");
        await Assert.That(back.Photo).IsEquivalentTo(new byte[] { 1, 2, 3, 255 });
        await Assert.That(PaprikaRecipe.FromBytes("not json"u8.ToArray())).IsNull();
    }
}
