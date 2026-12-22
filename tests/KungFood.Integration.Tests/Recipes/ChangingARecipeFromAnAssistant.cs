using FluentResults;
using KungFood.Application.RecipePhotos;
using KungFood.Application.Recipes;
using KungFood.Domain.Households;
using KungFood.Domain.Imports;
using KungFood.Domain.RecipePhotos;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.UseCases;
using KungFood.Testing;

namespace KungFood.Integration.Tests.Recipes;

public class ChangingARecipeFromAnAssistant
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private SaveRecipeFromAssistant CreateChangeCommand(
        Caller who,
        Recipe current,
        string title = "Lentil stew",
        AssistantSource? token = null
    ) =>
        new(
            who,
            token ?? new AssistantSource(Guid.NewGuid(), "Another token"),
            current.Id,
            current.Version,
            title,
            [new AssistantIngredientGroup(null, ["2 cups red lentils", "1 tsp cumin"])],
            [new AssistantStepGroup(null, ["Simmer everything."])]
        );

    [Test]
    public async Task A_change_replaces_the_recipe_whole_so_what_was_not_sent_is_gone()
    {
        var sam = await App.CreateHouseholdAsync();
        var made = await AssistantRecipes.Save(App, AssistantRecipes.CreateSaveCommand(sam));

        var changed = await AssistantRecipes.Save(
            App,
            CreateChangeCommand(sam, made.Recipe.Recipe)
        );

        var read = (await AssistantRecipes.Read(App, sam, made.Recipe.Recipe.Id)).Value;
        await Assert.That(changed.Made).IsFalse();
        await Assert.That(changed.Recipe.Recipe.Version).IsEqualTo(2);
        await Assert.That(read.Version).IsEqualTo(2);
        await Assert.That(read.Title).IsEqualTo("Lentil stew");
        await Assert
            .That(read.IngredientGroups.SelectMany(g => g.Lines).Select(l => l.Text))
            .IsEquivalentTo(["2 cups red lentils", "1 tsp cumin"]);
        await Assert.That(read.IngredientGroups.Count).IsEqualTo(1);
        await Assert
            .That(read.StepGroups.SelectMany(g => g.Steps).Select(s => s.Text))
            .IsEquivalentTo(["Simmer everything."]);
        await Assert.That(read.Yield).IsNull();
        await Assert.That(read.PrepMinutes).IsNull();
        await Assert.That(read.Notes).IsEmpty();
        await Assert.That(read.Tags).IsEmpty();
        await Assert.That(changed.Resembles).IsNull();
    }

    [Test]
    public async Task A_change_keeps_the_earlier_version_which_can_be_restored()
    {
        var sam = await App.CreateHouseholdAsync();
        var made = await AssistantRecipes.Save(App, AssistantRecipes.CreateSaveCommand(sam));
        var changed = await AssistantRecipes.Save(
            App,
            CreateChangeCommand(sam, made.Recipe.Recipe)
        );

        var versions = (
            await App.Send<Result<IReadOnlyList<RecipeVersionListing>>>(
                new ListRecipeVersions(sam, made.Recipe.Recipe.Id)
            )
        ).Value;
        var restored = (
            await App.Send<Result<Recipe>>(
                new RestoreRecipeVersion(
                    sam,
                    made.Recipe.Recipe.Id,
                    1,
                    changed.Recipe.Recipe.Version
                )
            )
        ).Value;

        await Assert.That(versions.Select(v => v.Version)).IsEquivalentTo([2, 1]);
        await Assert.That(restored.Title).IsEqualTo("Smoky lentil stew");
        await Assert.That(restored.Version).IsEqualTo(3);
        await Assert
            .That(restored.IngredientGroups.SelectMany(g => g.Lines).Select(l => l.Text))
            .Contains("2 tbsp olive oil");
    }

    [Test]
    public async Task A_change_made_after_someone_else_saved_is_refused_and_changes_nothing()
    {
        var sam = await App.CreateHouseholdAsync();
        var made = await AssistantRecipes.Save(App, AssistantRecipes.CreateSaveCommand(sam));
        var stale = CreateChangeCommand(sam, made.Recipe.Recipe);
        await AssistantRecipes.Save(
            App,
            CreateChangeCommand(sam, made.Recipe.Recipe, "Newer title")
        );

        var refused = await AssistantRecipes.TrySave(App, stale);

        await Assert.That(refused.HasError<RecipeVersionConflict>()).IsTrue();
        await Assert
            .That((await AssistantRecipes.Read(App, sam, made.Recipe.Recipe.Id)).Value.Title)
            .IsEqualTo("Newer title");
    }

    [Test]
    public async Task A_change_with_no_version_is_refused_naming_the_version()
    {
        var sam = await App.CreateHouseholdAsync();
        var made = await AssistantRecipes.Save(App, AssistantRecipes.CreateSaveCommand(sam));

        var refused = await AssistantRecipes.TrySave(
            App,
            CreateChangeCommand(sam, made.Recipe.Recipe) with
            {
                Version = null,
            }
        );

        await Assert
            .That(refused.Errors.OfType<RecipeInvalid>().Single().Field)
            .IsEqualTo("version");
    }

    [Test]
    public async Task A_change_keeps_the_original_source_and_does_not_take_the_changing_token_or_address()
    {
        var sam = await App.CreateHouseholdAsync();
        var made = await AssistantRecipes.Save(
            App,
            AssistantRecipes.CreateSaveCommand(sam, sourceUrl: "https://cooks.example/stew")
        );

        await AssistantRecipes.Save(
            App,
            CreateChangeCommand(sam, made.Recipe.Recipe) with
            {
                SourceUrl = "https://elsewhere.example/other",
            }
        );

        var provenance = (await AssistantRecipes.Read(App, sam, made.Recipe.Recipe.Id))
            .Value
            .Provenance!;
        await Assert.That(provenance).IsEqualTo(made.Recipe.Recipe.Provenance);
        await Assert.That(provenance.AssistantTokenName).IsEqualTo("Claude Code on my laptop");
        await Assert.That(provenance.SourceUrl).IsEqualTo(new Uri("https://cooks.example/stew"));
    }

    [Test]
    public async Task A_recipe_written_by_hand_stays_without_a_source_when_an_assistant_changes_it()
    {
        var sam = await App.CreateHouseholdAsync();
        var byHand = await RecipeHistoryScenes.CreatePancakes(App, sam);

        await AssistantRecipes.Save(App, CreateChangeCommand(sam, byHand));

        await Assert
            .That((await AssistantRecipes.Read(App, sam, byHand.Id)).Value.Provenance)
            .IsNull();
    }

    [Test]
    public async Task A_recipe_of_another_household_or_that_does_not_exist_is_no_such_recipe_and_is_left_alone()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        var made = await AssistantRecipes.Save(App, AssistantRecipes.CreateSaveCommand(sam));

        var theirs = await AssistantRecipes.TrySave(
            App,
            CreateChangeCommand(sam, made.Recipe.Recipe) with
            {
                Caller = alex,
            }
        );
        var missing = await AssistantRecipes.TrySave(
            App,
            CreateChangeCommand(sam, made.Recipe.Recipe) with
            {
                RecipeId = Guid.NewGuid(),
            }
        );

        await Assert.That(theirs.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(missing.HasError<NoSuchRecipe>()).IsTrue();
        await Assert
            .That((await AssistantRecipes.Read(App, sam, made.Recipe.Recipe.Id)).Value.Version)
            .IsEqualTo(1);
    }

    [Test]
    public async Task A_change_that_breaks_a_rule_is_refused_and_leaves_the_recipe_as_it_was()
    {
        var sam = await App.CreateHouseholdAsync();
        var made = await AssistantRecipes.Save(App, AssistantRecipes.CreateSaveCommand(sam));

        var refused = await AssistantRecipes.TrySave(
            App,
            CreateChangeCommand(sam, made.Recipe.Recipe, title: " ")
        );

        await Assert.That(refused.Errors.OfType<RecipeInvalid>().Single().Field).IsEqualTo("title");
        await Assert
            .That((await AssistantRecipes.Read(App, sam, made.Recipe.Recipe.Id)).Value.Version)
            .IsEqualTo(1);
    }

    [Test]
    public async Task A_change_reports_the_lines_the_parser_could_not_read()
    {
        var sam = await App.CreateHouseholdAsync();
        var made = await AssistantRecipes.Save(App, AssistantRecipes.CreateSaveCommand(sam));

        var changed = await AssistantRecipes.Save(
            App,
            CreateChangeCommand(sam, made.Recipe.Recipe) with
            {
                IngredientGroups = [new AssistantIngredientGroup("Spices", ["???"])],
            }
        );

        await Assert.That(changed.UnsureLines).IsEquivalentTo([new UnsureLine(1, "Spices", "???")]);
    }

    [Test]
    public async Task A_change_keeps_the_photo()
    {
        var sam = await App.CreateHouseholdAsync();
        var made = await AssistantRecipes.Save(App, AssistantRecipes.CreateSaveCommand(sam));
        await App.Send<Result<RecipePhoto>>(
            new AddRecipePhoto(sam, made.Recipe.Recipe.Id, GeneratedPictures.CreatePng(400, 300))
        );

        var changed = await AssistantRecipes.Save(
            App,
            CreateChangeCommand(sam, made.Recipe.Recipe)
        );

        var read = (await AssistantRecipes.Read(App, sam, changed.Recipe.Recipe.Id)).Value;
        await Assert.That(read.Photo).IsNotNull();
    }
}
