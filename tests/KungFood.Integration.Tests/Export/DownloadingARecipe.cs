using System.Text;
using System.Text.Json;
using FluentResults;
using KungFood.Application.Export;
using KungFood.Application.Recipes;
using KungFood.Domain.Imports;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.UseCases;
using KungFood.Repositories;
using TUnit.Assertions.Enums;
using static KungFood.Integration.Tests.Export.ExportScenes;

namespace KungFood.Integration.Tests.Export;

public class DownloadingARecipe
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task An_imported_recipe_is_written_in_full_as_schema_org_JSON_LD_with_its_source()
    {
        var sam = await App.CreateHouseholdAsync();
        await App.Keep(sam, ExportFixtures.CreateImportedApplePie());

        var file = await App.Download(sam, ExportFixtures.CreateFixedId(1));

        await Assert.That(file.ContentType).IsEqualTo("application/ld+json");
        await Assert.That(file.FileName).IsEqualTo("grand-mere-s-apple-pie.jsonld");
        await Assert
            .That(Encoding.UTF8.GetString(file.Content))
            .IsEqualTo(ExportFixtures.ReadExpectedFile("imported-apple-pie.jsonld"));
    }

    [Test]
    public async Task A_hand_written_recipe_has_no_source_no_times_and_one_flat_list_of_steps()
    {
        var sam = await App.CreateHouseholdAsync();
        await App.Keep(sam, ExportFixtures.CreateHandwrittenToast());

        var file = await App.Download(sam, ExportFixtures.CreateFixedId(2));

        await Assert
            .That(Encoding.UTF8.GetString(file.Content))
            .IsEqualTo(ExportFixtures.ReadExpectedFile("handwritten-toast.jsonld"));
    }

    [Test]
    public async Task The_same_recipe_gives_the_same_bytes_every_time()
    {
        var sam = await App.CreateHouseholdAsync();
        var pie = ExportFixtures.CreateImportedApplePie(ExportFixtures.CreateOwnIdGenerator());
        await App.Keep(sam, pie);

        var first = await App.Download(sam, pie.Id);
        var second = await App.Download(sam, pie.Id);

        await Assert.That(second.Content).IsEquivalentTo(first.Content);
    }

    [Test]
    public async Task Quantities_are_written_as_the_exact_fractions_they_are_stored_as()
    {
        var sam = await App.CreateHouseholdAsync();
        var pie = ExportFixtures.CreateImportedApplePie(ExportFixtures.CreateOwnIdGenerator());
        await App.Keep(sam, pie);

        var file = await App.Download(sam, pie.Id);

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
        var sam = await App.CreateHouseholdAsync();
        var pie = ExportFixtures.CreateImportedApplePie(ExportFixtures.CreateOwnIdGenerator());
        await App.Keep(sam, pie);

        var file = await App.Download(sam, pie.Id);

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
        var sam = await App.CreateHouseholdAsync();
        var recipe = ExportFixtures.CreateHandwrittenToast(
            ExportFixtures.CreateOwnIdGenerator()
        ) with
        {
            Title = title,
        };
        await App.Keep(sam, recipe);

        var file = await App.Download(sam, recipe.Id);

        await Assert.That(file.FileName).IsEqualTo(expected);
    }

    [Test]
    public async Task A_long_title_gives_a_name_of_at_most_60_characters_that_does_not_end_in_a_hyphen()
    {
        var sam = await App.CreateHouseholdAsync();
        var recipe = ExportFixtures.CreateHandwrittenToast(
            ExportFixtures.CreateOwnIdGenerator()
        ) with
        {
            Title = string.Join(' ', Enumerable.Repeat("slow roasted tomato", 8)),
        };
        await App.Keep(sam, recipe);

        var file = await App.Download(sam, recipe.Id);

        var stem = Path.GetFileNameWithoutExtension(file.FileName);
        await Assert.That(stem.Length).IsLessThanOrEqualTo(60);
        await Assert.That(stem).DoesNotEndWith("-");
        await Assert.That(stem).StartsWith("slow-roasted-tomato-slow");
    }

    [Test]
    public async Task A_recipe_of_another_household_and_one_that_does_not_exist_both_read_as_not_found()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        var toast = ExportFixtures.CreateHandwrittenToast(ExportFixtures.CreateOwnIdGenerator());
        await App.Keep(sam, toast);

        var theirs = await App.Send<Result<ExportedRecipeFile>>(new ExportRecipe(alex, toast.Id));
        var missing = await App.Send<Result<ExportedRecipeFile>>(
            new ExportRecipe(sam, Guid.NewGuid())
        );

        await Assert.That(theirs.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(missing.HasError<NoSuchRecipe>()).IsTrue();
    }

    [Test]
    public async Task The_file_is_what_the_recipe_page_reader_reads_back_from_a_page()
    {
        var sam = await App.CreateHouseholdAsync();
        var pie = (
            await App.Send<Result<Recipe>>(
                new CreateRecipe(
                    sam,
                    "Apple Pie: the \"best\"",
                    [
                        new IngredientGroupInput(
                            "Crust",
                            [new IngredientLineInput("1/3 cup butter", 1, 3, "cup", "butter", null)]
                        ),
                        new IngredientGroupInput(
                            null,
                            [new IngredientLineInput("6 apples", null, null, null, null, null)]
                        ),
                    ],
                    [
                        new StepGroupInput("Crust", [new("Rub the butter in.")]),
                        new StepGroupInput("Bake", [new("Bake 1 hour.")]),
                    ],
                    Facts: new RecipeFactsInput(
                        new YieldInput(6, 1, null, null, "servings"),
                        15,
                        60,
                        75,
                        Tags: ["Dessert", "Fall"]
                    )
                )
            )
        ).Value;
        var file = await App.Download(sam, pie.Id);
        var page =
            $"<html><head><script type=\"application/ld+json\">{Encoding.UTF8.GetString(file.Content)}</script></head><body></body></html>";

        var recipe = await App.UsePortAsync<IRecipePageReader, ExtractedRecipe?>(reader =>
            Task.FromResult(reader.Read(page, new Uri("https://example.test/pie")))
        );

        await Assert.That(recipe).IsNotNull();
        await Assert.That(recipe!.Title).IsEqualTo("Apple Pie: the \"best\"");
        await Assert
            .That(recipe.Ingredients)
            .IsEquivalentTo(["1/3 cup butter", "6 apples"], CollectionOrdering.Matching);
        await Assert
            .That(recipe.StepSections.Select(s => (s.Name!, string.Join("|", s.Steps))))
            .IsEquivalentTo(
                [("Crust", "Rub the butter in."), ("Bake", "Bake 1 hour.")],
                CollectionOrdering.Matching
            );
        await Assert.That(recipe.Yield).IsEqualTo("6 servings");
        await Assert.That(recipe.PrepTime).IsEqualTo(TimeSpan.FromMinutes(15));
        await Assert.That(recipe.CookTime).IsEqualTo(TimeSpan.FromMinutes(60));
        await Assert.That(recipe.TotalTime).IsEqualTo(TimeSpan.FromMinutes(75));
        await Assert.That(recipe.Keywords).IsEquivalentTo(["Dessert, Fall"]);
    }
}
