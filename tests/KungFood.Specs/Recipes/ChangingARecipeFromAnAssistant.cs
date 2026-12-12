using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Domain.Imports;
using KungFood.Domain.Recipes;
using KungFood.Specs.Archives;
using KungFood.Specs.Eaters;
using KungFood.Specs.Households;

namespace KungFood.Specs.Recipes;

public class ChangingARecipeFromAnAssistant
{
    private static SaveRecipeFromAssistant Change(
        SignedUpAccount who,
        Recipe current,
        string title = "Lentil stew",
        AssistantSource? token = null
    ) =>
        new(
            who.Caller,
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
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var made = await AssistantRecipes.Save(system, AssistantRecipes.Make(sam.Caller));

        var changed = await AssistantRecipes.Save(system, Change(sam, made.Recipe.Recipe));

        var read = (await AssistantRecipes.Read(system, sam, made.Recipe.Recipe.Id)).Value;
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
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var made = await AssistantRecipes.Save(system, AssistantRecipes.Make(sam.Caller));
        var changed = await AssistantRecipes.Save(system, Change(sam, made.Recipe.Recipe));

        var versions = (
            await system.Send<Result<IReadOnlyList<RecipeVersionListing>>>(
                new ListRecipeVersions(sam.Caller, made.Recipe.Recipe.Id)
            )
        ).Value;
        var restored = (
            await system.Send<Result<Recipe>>(
                new RestoreRecipeVersion(
                    sam.Caller,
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
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var made = await AssistantRecipes.Save(system, AssistantRecipes.Make(sam.Caller));
        var stale = Change(sam, made.Recipe.Recipe);
        await AssistantRecipes.Save(system, Change(sam, made.Recipe.Recipe, "Newer title"));

        var refused = await AssistantRecipes.TrySave(system, stale);

        await Assert.That(refused.HasError<RecipeChanged>()).IsTrue();
        await Assert
            .That((await AssistantRecipes.Read(system, sam, made.Recipe.Recipe.Id)).Value.Title)
            .IsEqualTo("Newer title");
    }

    [Test]
    public async Task A_change_with_no_version_is_refused_naming_the_version()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var made = await AssistantRecipes.Save(system, AssistantRecipes.Make(sam.Caller));

        var refused = await AssistantRecipes.TrySave(
            system,
            Change(sam, made.Recipe.Recipe) with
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
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var made = await AssistantRecipes.Save(
            system,
            AssistantRecipes.Make(sam.Caller, sourceUrl: "https://cooks.example/stew")
        );

        await AssistantRecipes.Save(
            system,
            Change(sam, made.Recipe.Recipe) with
            {
                SourceUrl = "https://elsewhere.example/other",
            }
        );

        var provenance = (await AssistantRecipes.Read(system, sam, made.Recipe.Recipe.Id))
            .Value
            .Provenance!;
        await Assert.That(provenance).IsEqualTo(made.Recipe.Recipe.Provenance);
        await Assert.That(provenance.AssistantTokenName).IsEqualTo("Claude Code on my laptop");
        await Assert.That(provenance.SourceUrl).IsEqualTo(new Uri("https://cooks.example/stew"));
    }

    [Test]
    public async Task A_recipe_written_by_hand_stays_without_a_source_when_an_assistant_changes_it()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var byHand = await RecipeHistoryFixtures.CreatePancakes(system, sam.Caller);

        await AssistantRecipes.Save(system, Change(sam, byHand));

        await Assert
            .That((await AssistantRecipes.Read(system, sam, byHand.Id)).Value.Provenance)
            .IsNull();
    }

    [Test]
    public async Task A_change_keeps_the_photo()
    {
        var (system, sam, _) = await BringingIn.StartAsync();
        await using var _ = system;
        var made = await AssistantRecipes.Save(system, AssistantRecipes.Make(sam.Caller));
        await BringingIn.Photograph(system, sam, made.Recipe.Recipe);

        var changed = await AssistantRecipes.Save(system, Change(sam, made.Recipe.Recipe));

        var read = (await AssistantRecipes.Read(system, sam, changed.Recipe.Recipe.Id)).Value;
        await Assert.That(read.Photo).IsNotNull();
    }

    [Test]
    public async Task A_recipe_of_another_household_or_that_does_not_exist_is_no_such_recipe_and_is_left_alone()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");
        var made = await AssistantRecipes.Save(system, AssistantRecipes.Make(sam.Caller));

        var theirs = await AssistantRecipes.TrySave(
            system,
            Change(sam, made.Recipe.Recipe) with
            {
                Caller = alex.Caller,
            }
        );
        var missing = await AssistantRecipes.TrySave(
            system,
            Change(sam, made.Recipe.Recipe) with
            {
                RecipeId = Guid.NewGuid(),
            }
        );

        await Assert.That(theirs.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(missing.HasError<NoSuchRecipe>()).IsTrue();
        await Assert
            .That((await AssistantRecipes.Read(system, sam, made.Recipe.Recipe.Id)).Value.Version)
            .IsEqualTo(1);
    }

    [Test]
    public async Task A_change_that_breaks_a_rule_is_refused_and_leaves_the_recipe_as_it_was()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var made = await AssistantRecipes.Save(system, AssistantRecipes.Make(sam.Caller));

        var refused = await AssistantRecipes.TrySave(
            system,
            Change(sam, made.Recipe.Recipe, title: " ")
        );

        await Assert.That(refused.Errors.OfType<RecipeInvalid>().Single().Field).IsEqualTo("title");
        await Assert
            .That((await AssistantRecipes.Read(system, sam, made.Recipe.Recipe.Id)).Value.Version)
            .IsEqualTo(1);
    }

    [Test]
    public async Task A_change_reports_the_lines_the_parser_could_not_read()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var made = await AssistantRecipes.Save(system, AssistantRecipes.Make(sam.Caller));

        var changed = await AssistantRecipes.Save(
            system,
            Change(sam, made.Recipe.Recipe) with
            {
                IngredientGroups = [new AssistantIngredientGroup("Spices", ["???"])],
            }
        );

        await Assert.That(changed.UnsureLines).IsEquivalentTo([new UnsureLine(1, "Spices", "???")]);
    }
}
