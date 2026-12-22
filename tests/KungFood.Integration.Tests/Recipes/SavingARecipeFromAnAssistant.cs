using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Domain.Households;
using KungFood.Domain.Imports;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.UseCases;
using KungFood.Kitchen;

namespace KungFood.Integration.Tests.Recipes;

public class SavingARecipeFromAnAssistant
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task A_recipe_is_made_with_every_line_read_as_the_pasted_text_import_reads_it()
    {
        var sam = await App.CreateHouseholdAsync();
        var pasted = ImportDraft
            .From(
                PastedTextReader.Read(
                    "Smoky lentil stew\n\nIngredients\n1½ cups brown lentils, rinsed\n2 tbsp olive oil\n1 onion, diced\nSalt, to taste\n\nMethod\nHeat the oil."
                )
            )!
            .IngredientGroups.SelectMany(g => g.Lines)
            .ToList();

        var saved = await AssistantRecipes.Save(App, AssistantRecipes.CreateSaveCommand(sam));

        var read = (await AssistantRecipes.Read(App, sam, saved.Recipe.Recipe.Id)).Value;
        var lines = read.IngredientGroups.SelectMany(g => g.Lines).ToList();
        await Assert.That(saved.Made).IsTrue();
        await Assert.That(read.Title).IsEqualTo("Smoky lentil stew");
        await Assert.That(read.Version).IsEqualTo(1);
        await Assert.That(lines.Select(l => l.Text)).IsEquivalentTo(pasted.Select(l => l.Text));
        await Assert
            .That(lines.Select(AssistantRecipes.DescribeLine))
            .IsEquivalentTo(pasted.Select(l => (l.Quantity, l.Food, l.Note)));
        await Assert
            .That(lines[0].Quantity)
            .IsEqualTo(Quantity.Exact(new Rational(3, 2), Unit.Cup));
        await Assert.That(lines[0].Food).IsEqualTo("brown lentils");
        await Assert
            .That(read.IngredientGroups.Select(g => g.Name))
            .IsEquivalentTo([null, "To finish"]);
    }

    [Test]
    public async Task The_facts_steps_and_tags_are_kept_and_the_answer_is_the_recipe_as_written_in_us_units()
    {
        var sam = await App.CreateHouseholdAsync();

        var saved = await AssistantRecipes.Save(App, AssistantRecipes.CreateSaveCommand(sam));

        var read = (await AssistantRecipes.Read(App, sam, saved.Recipe.Recipe.Id)).Value;
        await Assert.That(read.Yield).IsEqualTo(new RecipeYield(4, null, "servings"));
        await Assert.That(read.PrepMinutes).IsEqualTo(10);
        await Assert.That(read.CookMinutes).IsEqualTo(30);
        await Assert.That(read.TotalMinutes).IsEqualTo(40);
        await Assert.That(read.Notes).IsEquivalentTo(["Keeps for three days."]);
        await Assert.That(read.Tags).IsEquivalentTo(["dinner", "Soup"]);
        await Assert
            .That(read.StepGroups.SelectMany(g => g.Steps).Select(s => s.Text))
            .IsEquivalentTo(["Heat the oil.", "Simmer the lentils for 25 minutes."]);
        await Assert.That(saved.Recipe.Scale).IsEqualTo(Rational.One);
        await Assert.That(saved.Recipe.Units).IsEqualTo(RecipeUnits.Us);
        await Assert.That(saved.Recipe.YieldText).IsEqualTo("4 servings");
    }

    [Test]
    public async Task A_recipe_made_records_the_token_by_name_and_id_and_the_source_address_and_when()
    {
        var sam = await App.CreateHouseholdAsync();
        App.Clock.Set(new DateTimeOffset(2026, 12, 8, 10, 0, 0, TimeSpan.Zero));
        var now = App.Clock.GetUtcNow();

        var saved = await AssistantRecipes.Save(
            App,
            AssistantRecipes.CreateSaveCommand(sam, sourceUrl: " https://cooks.example/stew ")
        );

        var provenance = (await AssistantRecipes.Read(App, sam, saved.Recipe.Recipe.Id))
            .Value
            .Provenance!;
        await Assert.That(provenance.Method).IsEqualTo(ExtractionSource.AssistantSaved);
        await Assert.That(provenance.Kind).IsEqualTo(RecipeSourceKind.Assistant);
        await Assert.That(provenance.AssistantTokenName).IsEqualTo("Claude Code on my laptop");
        await Assert.That(provenance.AssistantTokenId).IsEqualTo(AssistantRecipes.Laptop.TokenId);
        await Assert.That(provenance.SourceUrl).IsEqualTo(new Uri("https://cooks.example/stew"));
        await Assert.That(provenance.ImportId).IsNull();
        await Assert.That(provenance.ImportedAt).IsEqualTo(now);
        await Assert.That(provenance.ParserVersion).IsEqualTo(IngredientLineParser.Version);
    }

    [Test]
    public async Task A_recipe_made_without_a_source_address_has_none()
    {
        var sam = await App.CreateHouseholdAsync();

        var saved = await AssistantRecipes.Save(App, AssistantRecipes.CreateSaveCommand(sam));

        await Assert.That(saved.Recipe.Recipe.Provenance!.SourceUrl).IsNull();
    }

    [Test]
    [Arguments("ftp://cooks.example/stew")]
    [Arguments("cooks.example/stew")]
    [Arguments("https://user:secret@cooks.example/stew")]
    [Arguments("javascript:alert(1)")]
    public async Task A_source_that_is_not_a_plain_web_address_is_refused_and_nothing_is_saved(
        string address
    )
    {
        var sam = await App.CreateHouseholdAsync();

        var refused = await AssistantRecipes.TrySave(
            App,
            AssistantRecipes.CreateSaveCommand(sam, sourceUrl: address)
        );

        await Assert
            .That(refused.Errors.OfType<RecipeInvalid>().Single().Field)
            .IsEqualTo("sourceUrl");
        await Assert.That(await ListRecipesAsync(sam)).IsEmpty();
    }

    [Test]
    public async Task A_line_the_parser_cannot_read_is_saved_as_written_and_named_with_its_group()
    {
        var sam = await App.CreateHouseholdAsync();
        IReadOnlyList<AssistantIngredientGroup> ingredients =
        [
            new(null, ["2 cups flour", "1/0 cup butter"]),
            new("Glaze", ["???", "1 cup sugar"]),
        ];

        var saved = await AssistantRecipes.Save(
            App,
            AssistantRecipes.CreateSaveCommand(sam, ingredients: ingredients)
        );

        await Assert
            .That(saved.UnsureLines)
            .IsEquivalentTo([
                new UnsureLine(1, null, "1/0 cup butter"),
                new UnsureLine(2, "Glaze", "???"),
            ]);
        var lines = (await AssistantRecipes.Read(App, sam, saved.Recipe.Recipe.Id))
            .Value.IngredientGroups.SelectMany(g => g.Lines)
            .ToList();
        await Assert.That(lines[1].Text).IsEqualTo("1/0 cup butter");
        await Assert.That(lines[1].Quantity).IsNull();
        await Assert.That(lines[1].Food).IsNull();
    }

    [Test]
    public async Task A_recipe_whose_lines_all_read_has_no_unsure_lines()
    {
        var sam = await App.CreateHouseholdAsync();

        var saved = await AssistantRecipes.Save(App, AssistantRecipes.CreateSaveCommand(sam));

        await Assert.That(saved.UnsureLines).IsEmpty();
        await Assert.That(saved.Resembles).IsNull();
    }

    [Test]
    public async Task A_recipe_that_looks_like_one_the_household_has_is_still_saved_and_names_it()
    {
        var sam = await App.CreateHouseholdAsync();
        var first = await AssistantRecipes.Save(App, AssistantRecipes.CreateSaveCommand(sam));

        var second = await AssistantRecipes.Save(App, AssistantRecipes.CreateSaveCommand(sam));

        await Assert.That(second.Made).IsTrue();
        await Assert.That(second.Recipe.Recipe.Id).IsNotEqualTo(first.Recipe.Recipe.Id);
        await Assert.That(second.Resembles!.RecipeId).IsEqualTo(first.Recipe.Recipe.Id);
        await Assert.That(second.Resembles.Title).IsEqualTo("Smoky lentil stew");
        await Assert.That((await ListRecipesAsync(sam)).Count).IsEqualTo(2);
    }

    [Test]
    public async Task A_recipe_with_the_same_source_address_as_one_the_household_has_names_it()
    {
        var sam = await App.CreateHouseholdAsync();
        var first = await AssistantRecipes.Save(
            App,
            AssistantRecipes.CreateSaveCommand(sam, sourceUrl: "https://cooks.example/stew")
        );

        var second = await AssistantRecipes.Save(
            App,
            AssistantRecipes.CreateSaveCommand(
                sam,
                title: "Something else",
                ingredients: [new(null, ["3 eggs"])],
                sourceUrl: "https://cooks.example/stew"
            )
        );

        await Assert.That(second.Resembles!.RecipeId).IsEqualTo(first.Recipe.Recipe.Id);
        await Assert.That(second.Resembles.Reason).IsEqualTo(DuplicateReason.SameSource);
    }

    [Test]
    public async Task A_recipe_another_household_has_is_not_named_as_alike()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        await AssistantRecipes.Save(App, AssistantRecipes.CreateSaveCommand(alex));

        var saved = await AssistantRecipes.Save(App, AssistantRecipes.CreateSaveCommand(sam));

        await Assert.That(saved.Resembles).IsNull();
    }

    [Test]
    public async Task A_recipe_made_is_the_households_own_and_another_household_cannot_read_it()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();

        var saved = await AssistantRecipes.Save(App, AssistantRecipes.CreateSaveCommand(sam));

        await Assert
            .That(
                (
                    await AssistantRecipes.Read(App, alex, saved.Recipe.Recipe.Id)
                ).HasError<NoSuchRecipe>()
            )
            .IsTrue();
        await Assert.That(await ListRecipesAsync(alex)).IsEmpty();
    }

    [Test]
    public async Task A_recipe_made_has_one_version_saved_by_the_token_s_member()
    {
        var sam = await App.CreateHouseholdAsync();

        var saved = await AssistantRecipes.Save(App, AssistantRecipes.CreateSaveCommand(sam));

        var versions = (
            await App.Send<Result<IReadOnlyList<RecipeVersionListing>>>(
                new ListRecipeVersions(sam, saved.Recipe.Recipe.Id)
            )
        ).Value;
        await Assert.That(versions.Single().Version).IsEqualTo(1);
        await Assert.That(versions.Single().SavedBy).IsEqualTo(sam.AccountId);
    }

    [Test]
    [Arguments("", "title")]
    [Arguments("   ", "title")]
    public async Task A_recipe_with_no_title_is_refused_naming_the_title(string title, string field)
    {
        var sam = await App.CreateHouseholdAsync();

        var refused = await AssistantRecipes.TrySave(
            App,
            AssistantRecipes.CreateSaveCommand(sam, title: title)
        );

        await Assert.That(refused.Errors.OfType<RecipeInvalid>().Single().Field).IsEqualTo(field);
        await Assert.That(await ListRecipesAsync(sam)).IsEmpty();
    }

    [Test]
    public async Task A_title_a_line_or_a_step_that_is_too_long_or_blank_is_refused_naming_where()
    {
        var sam = await App.CreateHouseholdAsync();

        var longTitle = await AssistantRecipes.TrySave(
            App,
            AssistantRecipes.CreateSaveCommand(
                sam,
                title: new string('x', RecipeRules.TitleMaxLength + 1)
            )
        );
        var blankLine = await AssistantRecipes.TrySave(
            App,
            AssistantRecipes.CreateSaveCommand(sam, ingredients: [new(null, ["2 eggs", "  "])])
        );
        var blankStep = await AssistantRecipes.TrySave(
            App,
            AssistantRecipes.CreateSaveCommand(sam, steps: [new(null, ["Stir.", ""])])
        );

        await Assert
            .That(longTitle.Errors.OfType<RecipeInvalid>().Single().Field)
            .IsEqualTo("title");
        await Assert
            .That(blankLine.Errors.OfType<RecipeInvalid>().Single().Field)
            .IsEqualTo("ingredientGroups[0].lines[1].text");
        await Assert
            .That(blankStep.Errors.OfType<RecipeInvalid>().Single().Field)
            .IsEqualTo("stepGroups[0].steps[1]");
        await Assert.That(await ListRecipesAsync(sam)).IsEmpty();
    }

    [Test]
    public async Task A_tag_the_app_would_refuse_and_a_time_out_of_range_and_an_unreadable_yield_are_refused()
    {
        var sam = await App.CreateHouseholdAsync();

        var tags = await AssistantRecipes.TrySave(
            App,
            AssistantRecipes.CreateSaveCommand(sam, tags: [new string('t', 100)])
        );
        var time = await AssistantRecipes.TrySave(
            App,
            AssistantRecipes.CreateSaveCommand(sam) with
            {
                CookMinutes = 0,
            }
        );
        var yield = await AssistantRecipes.TrySave(
            App,
            AssistantRecipes.CreateSaveCommand(
                sam,
                yield: new string('y', RecipeRules.YieldUnitMaxLength + 1)
            )
        );

        await Assert.That(tags.HasError<RecipeTagInvalid>()).IsTrue();
        await Assert
            .That(time.Errors.OfType<RecipeInvalid>().Single().Field)
            .IsEqualTo("cookMinutes");
        await Assert.That(yield.Errors.OfType<RecipeInvalid>().Single().Field).IsEqualTo("yield");
        await Assert.That(await ListRecipesAsync(sam)).IsEmpty();
    }

    [Test]
    public async Task A_version_cannot_be_given_when_making_a_recipe()
    {
        var sam = await App.CreateHouseholdAsync();

        var refused = await AssistantRecipes.TrySave(
            App,
            AssistantRecipes.CreateSaveCommand(sam) with
            {
                Version = 1,
            }
        );

        await Assert
            .That(refused.Errors.OfType<RecipeInvalid>().Single().Field)
            .IsEqualTo("version");
    }

    [Test]
    public async Task A_recipe_with_no_yield_or_notes_is_made_without_them()
    {
        var sam = await App.CreateHouseholdAsync();

        var saved = await AssistantRecipes.Save(
            App,
            AssistantRecipes.CreateSaveCommand(sam, yield: null) with
            {
                Notes = null,
                Tags = null,
                PrepMinutes = null,
                CookMinutes = null,
                TotalMinutes = null,
            }
        );

        var read = saved.Recipe.Recipe;
        await Assert.That(read.Yield).IsNull();
        await Assert.That(read.Notes).IsEmpty();
        await Assert.That(read.Tags).IsEmpty();
    }

    private async Task<IReadOnlyList<RecipeListing>> ListRecipesAsync(Caller who) =>
        (await App.Send<Result<IReadOnlyList<RecipeListing>>>(new ListRecipes(who))).Value;
}
