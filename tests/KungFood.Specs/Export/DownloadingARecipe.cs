using System.Text;
using System.Text.Json;
using FluentResults;
using KungFood.Application.Export;
using KungFood.Application.Recipes;
using KungFood.Specs.Eaters;
using KungFood.Specs.Imports;
using KungFood.Specs.Recipes;
using KungFood.Testing;
using TUnit.Assertions.Enums;

namespace KungFood.Specs.Export;

public class DownloadingARecipe
{
    private static async Task<(SpecSystem System, SignedUpAccount Sam)> StartAsync()
    {
        var system = await ImportsSystem.StartAsync();
        return (system, await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam"));
    }

    internal static async Task Keep(
        SpecSystem system,
        SignedUpAccount who,
        KungFood.Domain.Recipes.Recipe recipe
    ) =>
        await system
            .Fake<InMemoryRecipeRepository>()
            .AddAsync(who.Caller.HouseholdId, recipe, who.AccountId);

    private static async Task<RecipeFile> Download(
        SpecSystem system,
        SignedUpAccount who,
        Guid recipeId
    ) => (await system.Send<Result<RecipeFile>>(new ExportRecipe(who.Caller, recipeId))).Value;

    [Test]
    public async Task An_imported_recipe_is_written_in_full_as_schema_org_JSON_LD_with_its_source()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        await Keep(system, sam, ExportFixtures.ImportedApplePie());

        var file = await Download(system, sam, ExportFixtures.Id(1));

        await Assert.That(file.ContentType).IsEqualTo("application/ld+json");
        await Assert.That(file.FileName).IsEqualTo("grand-mere-s-apple-pie.jsonld");
        await Assert
            .That(Encoding.UTF8.GetString(file.Content))
            .IsEqualTo(ExportFixtures.Expected("imported-apple-pie.jsonld"));
    }

    [Test]
    public async Task A_hand_written_recipe_has_no_source_no_times_and_one_flat_list_of_steps()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        await Keep(system, sam, ExportFixtures.HandwrittenToast());

        var file = await Download(system, sam, ExportFixtures.Id(2));

        await Assert
            .That(Encoding.UTF8.GetString(file.Content))
            .IsEqualTo(ExportFixtures.Expected("handwritten-toast.jsonld"));
    }

    [Test]
    public async Task The_same_recipe_gives_the_same_bytes_every_time()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        await Keep(system, sam, ExportFixtures.ImportedApplePie());

        var first = await Download(system, sam, ExportFixtures.Id(1));
        var second = await Download(system, sam, ExportFixtures.Id(1));

        await Assert.That(second.Content).IsEquivalentTo(first.Content);
    }

    [Test]
    public async Task Quantities_are_written_as_the_exact_fractions_they_are_stored_as()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        await Keep(system, sam, ExportFixtures.ImportedApplePie());

        var file = await Download(system, sam, ExportFixtures.Id(1));

        using var document = JsonDocument.Parse(file.Content);
        var butter = document
            .RootElement.GetProperty("kungFood")
            .GetProperty("ingredientGroups")[0]
            .GetProperty("lines")[1];
        await Assert
            .That(butter.GetProperty("quantity").GetProperty("numerator").GetInt64())
            .IsEqualTo(1);
        await Assert
            .That(butter.GetProperty("quantity").GetProperty("denominator").GetInt64())
            .IsEqualTo(3);
        await Assert.That(butter.GetProperty("unit").GetString()).IsEqualTo("cup");
        var sugar = document
            .RootElement.GetProperty("kungFood")
            .GetProperty("ingredientGroups")[1]
            .GetProperty("lines")[0];
        await Assert
            .That(sugar.GetProperty("quantity").GetProperty("numerator").GetInt64())
            .IsEqualTo(2);
        await Assert
            .That(sugar.GetProperty("quantityTo").GetProperty("numerator").GetInt64())
            .IsEqualTo(3);
    }

    [Test]
    public async Task The_ingredients_are_the_original_text_in_order_and_the_groups_are_kept_under_the_extension()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        await Keep(system, sam, ExportFixtures.ImportedApplePie());

        var file = await Download(system, sam, ExportFixtures.Id(1));

        using var document = JsonDocument.Parse(file.Content);
        var ingredients = document
            .RootElement.GetProperty("recipeIngredient")
            .EnumerateArray()
            .Select(i => i.GetString()!);
        await Assert
            .That(ingredients)
            .IsEquivalentTo(
                [
                    "2 1/2 cups flour",
                    "1/3 cup cold butter, cubed",
                    "pinch of salt",
                    "2-3 tbsp sugar",
                    "6 apples, peeled",
                ],
                CollectionOrdering.Matching
            );
        var groups = document
            .RootElement.GetProperty("kungFood")
            .GetProperty("ingredientGroups")
            .EnumerateArray()
            .Select(g => g.GetProperty("name").GetString()!);
        await Assert
            .That(groups)
            .IsEquivalentTo(["For the crust", "For the filling"], CollectionOrdering.Matching);
    }

    [Test]
    [Arguments("Crème Brûlée", "creme-brulee.jsonld")]
    [Arguments("  Mum's   \"Best\" Stew!! ", "mum-s-best-stew.jsonld")]
    [Arguments("!!!", "recipe.jsonld")]
    [Arguments("日本語", "recipe.jsonld")]
    public async Task The_file_is_named_after_the_title_in_plain_ASCII(
        string title,
        string expected
    )
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var recipe = ExportFixtures.HandwrittenToast() with { Title = title };
        await Keep(system, sam, recipe);

        var file = await Download(system, sam, recipe.Id);

        await Assert.That(file.FileName).IsEqualTo(expected);
    }

    [Test]
    public async Task A_long_title_gives_a_name_of_at_most_60_characters_that_does_not_end_in_a_hyphen()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var recipe = ExportFixtures.HandwrittenToast() with
        {
            Title = string.Join(' ', Enumerable.Repeat("slow roasted tomato", 8)),
        };
        await Keep(system, sam, recipe);

        var file = await Download(system, sam, recipe.Id);

        var stem = Path.GetFileNameWithoutExtension(file.FileName);
        await Assert.That(stem.Length).IsLessThanOrEqualTo(60);
        await Assert.That(stem).DoesNotEndWith("-");
        await Assert.That(stem).StartsWith("slow-roasted-tomato-slow");
    }

    [Test]
    public async Task A_recipe_of_another_household_and_one_that_does_not_exist_both_read_as_not_found()
    {
        var (system, sam) = await StartAsync();
        await using var _ = system;
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");
        await Keep(system, sam, ExportFixtures.HandwrittenToast());

        var theirs = await system.Send<Result<RecipeFile>>(
            new ExportRecipe(alex.Caller, ExportFixtures.Id(2))
        );
        var missing = await system.Send<Result<RecipeFile>>(
            new ExportRecipe(sam.Caller, Guid.NewGuid())
        );

        await Assert.That(theirs.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(missing.HasError<NoSuchRecipe>()).IsTrue();
    }
}
