using FluentResults;
using KungFood.Application.Cookbooks;
using KungFood.Application.CookLog;
using KungFood.Application.PublicCookbooks;
using KungFood.Application.RecipePhotos;
using KungFood.Application.Recipes;
using KungFood.Domain.Blobs;
using KungFood.Domain.CookLog;
using KungFood.Domain.Imports;
using KungFood.Domain.PublicCookbooks;
using KungFood.Domain.RecipePhotos;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.Cookbooks;
using KungFood.Integration.Tests.UseCases;
using KungFood.Testing;
using TUnit.Assertions.Enums;

namespace KungFood.Integration.Tests.PublicCookbooks;

// Scenario numbers are those of issue 370. The reader is signed in nowhere: every message carries the token and nothing else.
public class ReadingAPublicCookbook
{
    private const string Origin = "https://kung.example";

    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private Task<Result<PublicCookbookPage>> Cookbook(string token) =>
        App.Send<Result<PublicCookbookPage>>(new ReadPublicCookbook(token));

    private Task<Result<PublicRecipePage>> RecipePage(string token, Guid id) =>
        App.Send<Result<PublicRecipePage>>(new ReadPublicRecipe(token, id, Origin));

    [Test]
    public async Task One_The_page_has_the_name_the_description_and_the_recipes_in_the_cookbooks_order()
    {
        var (a, _) = await App.TwoHouseholdsAsync();
        var cookbook = await App.MakeCookbook(a, "Weeknights", "Quick and kind.");
        foreach (var title in new[] { "Pie", "Soup", "Bread" })
            await App.Add(a, cookbook, await App.MakeRecipe(a, title));
        var order = (await App.Opened(a, cookbook)).Recipes.Select(r => r.Id).Reverse().ToList();
        await App.Send<Result>(new SetCookbookOrder(a, cookbook.Id, order));
        var link = await App.Send<Result<PublicCookbookLink>>(
            new TurnOnPublicCookbookLink(a, cookbook.Id)
        );

        var page = (await Cookbook(link.Value.Token)).Value;

        await Assert.That(page.Name).IsEqualTo("Weeknights");
        await Assert.That(page.Description).IsEqualTo("Quick and kind.");
        await Assert
            .That(page.Recipes.Select(r => r.Id))
            .IsEquivalentTo(order, CollectionOrdering.Matching);
        foreach (var id in order)
            await Assert.That((await RecipePage(link.Value.Token, id)).IsSuccess).IsTrue();
    }

    [Test]
    public async Task Ten_The_page_has_each_section_that_holds_a_recipe_with_its_recipes_and_no_empty_one()
    {
        var (a, _) = await App.TwoHouseholdsAsync();
        var (cookbook, link) = await App.PublishedAsync(
            a,
            "Weeknights",
            "Rice",
            "Lentil soup",
            "Rye"
        );
        var opened = await App.Opened(a, cookbook);
        var (rice, soup, rye) = (opened.Recipes[0], opened.Recipes[1], opened.Recipes[2]);
        var soups = await App.MakeSection(a, cookbook, "Soups");
        var empty = await App.MakeSection(a, cookbook, "Empty");
        var bakes = await App.MakeSection(a, cookbook, "Bakes");
        await App.Order(a, cookbook, [rice.Id], (soups, [soup.Id]), (empty, []), (bakes, [rye.Id]));

        var page = (await Cookbook(link.Token)).Value;

        await Assert
            .That(page.Sections.Select(s => s.Name))
            .IsEquivalentTo(["Soups", "Bakes"], CollectionOrdering.Matching);
        await Assert.That(page.Sections[0].RecipeIds).IsEquivalentTo([soup.Id]);
        await Assert.That(page.Sections[1].RecipeIds).IsEquivalentTo([rye.Id]);
        await Assert.That(page.Recipes.Count).IsEqualTo(3);
    }

    [Test]
    public async Task Five_The_page_shows_the_cookbook_as_it_is_now_and_a_recipe_taken_out_is_not_found()
    {
        var (a, _) = await App.TwoHouseholdsAsync();
        var (cookbook, link) = await App.PublishedAsync(a, "Weeknights", "Pie", "Soup");
        var opened = await App.Opened(a, cookbook);
        var pie = opened.Recipes.Single(r => r.Title == "Pie");
        var soup = opened.Recipes.Single(r => r.Title == "Soup");

        await App.Send<Result<Recipe>>(new UpdateRecipe(a, pie.Id, 1, "Apple pie", [], []));
        await App.Add(a, cookbook, await App.MakeRecipe(a, "Salad"));
        await App.Send<Result>(new RemoveRecipeFromCookbook(a, cookbook.Id, soup.Id));

        await Assert
            .That((await Cookbook(link.Token)).Value.Recipes.Select(r => r.Title))
            .IsEquivalentTo(["Apple pie", "Salad"], CollectionOrdering.Matching);
        await Assert
            .That((await RecipePage(link.Token, pie.Id)).Value.Recipe.Title)
            .IsEqualTo("Apple pie");
        await Assert
            .That((await RecipePage(link.Token, soup.Id)).HasError<NoSuchPublicPage>())
            .IsTrue();
    }

    [Test]
    public async Task Six_A_recipe_of_the_household_that_is_not_in_the_cookbook_is_not_found_nor_is_its_photo()
    {
        var (a, _) = await App.TwoHouseholdsAsync();
        var (_, link) = await App.PublishedAsync(a, "Weeknights", "Pie");
        var outside = await App.MakeRecipe(a, "Secret stew");

        var page = await RecipePage(link.Token, outside.Id);
        var photo = await App.Send<Result<Blob>>(
            new ReadPublicRecipePhotoImage(link.Token, outside.Id, "320.webp")
        );

        await Assert.That(page.HasError<NoSuchPublicPage>()).IsTrue();
        await Assert.That(photo.HasError<NoSuchPublicPage>()).IsTrue();
    }

    [Test]
    public async Task A_token_no_link_has_or_that_is_not_shaped_like_one_is_not_found_for_every_message()
    {
        var (a, _) = await App.TwoHouseholdsAsync();
        var (cookbook, link) = await App.PublishedAsync(a, "Weeknights", "Pie");
        var pie = (await App.Opened(a, cookbook)).Recipes.Single();
        var unknown = PublicCookbookRules.NewToken();

        foreach (
            var token in new[]
            {
                unknown,
                "x",
                "",
                null,
                new string('a', 44),
                link.Token[..42] + "!",
            }
        )
        {
            await Assert.That((await Cookbook(token!)).HasError<NoSuchPublicPage>()).IsTrue();
            await Assert
                .That((await RecipePage(token!, pie.Id)).HasError<NoSuchPublicPage>())
                .IsTrue();
            await Assert
                .That(
                    (
                        await App.Send<Result<Blob>>(
                            new ReadPublicRecipePhotoImage(token, pie.Id, "320.webp")
                        )
                    ).HasError<NoSuchPublicPage>()
                )
                .IsTrue();
        }
    }

    [Test]
    public async Task Seven_The_recipe_has_no_tags_cook_log_file_name_or_ids_of_ours_in_it_or_in_its_json_ld()
    {
        var (a, _) = await App.TwoHouseholdsAsync();
        var cookbook = await App.MakeCookbook(a, "Weeknights");
        var recipe = (
            await App.Send<Result<Recipe>>(
                new CreateRecipe(
                    a,
                    "Pancakes",
                    [
                        new IngredientGroupDraft(
                            "Batter",
                            [new IngredientLineDraft("1 cup flour", 1, 1, "cup", "flour", null)]
                        ),
                    ],
                    [new StepGroupDraft(null, [new StepDraft("Whisk.")])],
                    Facts: new RecipeFactsDraft(
                        Notes: ["Good cold."],
                        PrepMinutes: 5,
                        Tags: ["breakfast"]
                    ),
                    Provenance: new RecipeProvenance(
                        null,
                        ExtractedMethod.DocumentText,
                        null,
                        DateTimeOffset.UtcNow,
                        1,
                        FileName: "grandmas-book.pdf"
                    )
                )
            )
        ).Value;
        await App.Add(a, cookbook, recipe);
        await App.Send<Result<CookLogEntry>>(
            new RecordCookLogEntry(
                a,
                recipe.Id,
                new CookLogDraft(new DateOnly(2026, 12, 8), 1, 1, "Burnt the first.", [])
            )
        );
        var link = (
            await App.Send<Result<PublicCookbookLink>>(new TurnOnPublicCookbookLink(a, cookbook.Id))
        ).Value;

        var page = (await RecipePage(link.Token, recipe.Id)).Value;
        var listed = (await Cookbook(link.Token)).Value.Recipes.Single();

        await Assert.That(page.Recipe.Tags).IsEmpty();
        await Assert.That(page.Recipe.CookLog).IsNull();
        await Assert.That(page.Recipe.Provenance).IsNull();
        await Assert.That(page.Recipe.Notes).IsEquivalentTo(["Good cold."]);
        await Assert.That(listed.Tags).IsNull();
        await Assert.That(listed.LastCookedOn).IsNull();
        foreach (
            var leaked in new[]
            {
                "grandmas",
                "breakfast",
                "kungFood",
                "Burnt",
                recipe.Id.ToString(),
            }
        )
            await Assert.That(page.JsonLd).DoesNotContain(leaked);
        await Assert.That(page.JsonLd).Contains("\"@type\": \"Recipe\"");
        await Assert.That(page.JsonLd).Contains("1 cup flour");
    }

    [Test]
    public async Task Eight_The_json_ld_cannot_close_a_script_and_holds_the_source_address_of_a_recipe_that_has_one()
    {
        var (a, _) = await App.TwoHouseholdsAsync();
        var cookbook = await App.MakeCookbook(a, "Weeknights");
        var recipe = (
            await App.Send<Result<Recipe>>(
                new CreateRecipe(
                    a,
                    "Pie </script><b>x</b> & more",
                    [],
                    [new StepGroupDraft(null, [new StepDraft("Bake </script>.")])],
                    Provenance: new RecipeProvenance(
                        new Uri("https://example.com/pie"),
                        ExtractedMethod.JsonLd,
                        null,
                        DateTimeOffset.UtcNow,
                        1
                    )
                )
            )
        ).Value;
        await App.Add(a, cookbook, recipe);
        var link = (
            await App.Send<Result<PublicCookbookLink>>(new TurnOnPublicCookbookLink(a, cookbook.Id))
        ).Value;

        var page = (await RecipePage(link.Token, recipe.Id)).Value;

        await Assert.That(page.JsonLd).DoesNotContain("</script>");
        await Assert.That(page.JsonLd).DoesNotContain("<b>");
        await Assert.That(page.JsonLd).Contains("https://example.com/pie");
        await Assert.That(page.Recipe.Title).IsEqualTo("Pie </script><b>x</b> & more");
    }

    [Test]
    public async Task A_photo_that_is_ready_is_shown_and_read_by_its_variant_and_one_that_is_not_is_left_out()
    {
        var (a, _) = await App.TwoHouseholdsAsync();
        var (cookbook, link) = await App.PublishedAsync(a, "Weeknights", "Pie", "Soup");
        var opened = await App.Opened(a, cookbook);
        var pie = opened.Recipes.Single(r => r.Title == "Pie");
        var soup = opened.Recipes.Single(r => r.Title == "Soup");
        await App.Send<Result<RecipePhoto>>(new AddRecipePhoto(a, pie.Id, Pictures.Png(700, 500)));
        var broken = Pictures.Png(300, 300);
        App.Images.Of(broken).VariantRefusal = KungFood.Domain.Images.ImageRefusal.Damaged;
        await App.Send<Result<RecipePhoto>>(new AddRecipePhoto(a, soup.Id, broken));
        await Eventually.Must(
            async () =>
                (await App.Send<Result<Recipe>>(new GetRecipe(a, pie.Id))).Value.Photo
                    is { State: RecipePhotoState.Ready }
                && (await App.Send<Result<Recipe>>(new GetRecipe(a, soup.Id))).Value.Photo
                    is { State: RecipePhotoState.Failed },
            "the photos to be made"
        );

        var page = (await Cookbook(link.Token)).Value;
        var recipe = (await RecipePage(link.Token, pie.Id)).Value;
        var largest = recipe.Recipe.Photo!.Variants.Single(v =>
            v.Format == PhotoVariantFormat.WebP && v.Edge == 640
        );
        var image = await App.Send<Result<Blob>>(
            new ReadPublicRecipePhotoImage(link.Token, pie.Id, largest.Name)
        );
        var failed = await App.Send<Result<Blob>>(
            new ReadPublicRecipePhotoImage(link.Token, soup.Id, "320.webp")
        );
        var missing = await App.Send<Result<Blob>>(
            new ReadPublicRecipePhotoImage(link.Token, pie.Id, "999.webp")
        );

        await Assert
            .That(page.Recipes.Single(r => r.Id == pie.Id).Photo!.State)
            .IsEqualTo(RecipePhotoState.Ready);
        await Assert.That(page.Recipes.Single(r => r.Id == soup.Id).Photo).IsNull();
        await Assert.That(image.Value.ContentType).IsEqualTo("image/webp");
        await Assert.That(failed.HasError<NoSuchPublicPage>()).IsTrue();
        await Assert.That(missing.HasError<NoSuchPublicPage>()).IsTrue();
        await Assert
            .That(recipe.JsonLd)
            .Contains(
                $"\"image\": \"{Origin}{PublicCookbookRules.PhotoPath(link.Token, pie.Id, recipe.Recipe.Photo!, PublicCookbookRules.PreviewVariant(recipe.Recipe.Photo)!)}\""
            );

        await App.Send<Result>(new TurnOffPublicCookbookLink(a, cookbook.Id));
        await Assert
            .That(
                (
                    await App.Send<Result<Blob>>(
                        new ReadPublicRecipePhotoImage(link.Token, pie.Id, largest.Name)
                    )
                ).HasError<NoSuchPublicPage>()
            )
            .IsTrue();
    }
}
