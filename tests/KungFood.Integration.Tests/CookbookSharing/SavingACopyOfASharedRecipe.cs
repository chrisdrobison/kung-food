using FluentResults;
using KungFood.Application.Cookbooks;
using KungFood.Application.CookbookSharing;
using KungFood.Application.RecipePhotos;
using KungFood.Application.Recipes;
using KungFood.Domain.Cookbooks;
using KungFood.Domain.CookbookSharing;
using KungFood.Domain.Households;
using KungFood.Domain.Images;
using KungFood.Domain.Imports;
using KungFood.Domain.RecipePhotos;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.Cookbooks;
using KungFood.Integration.Tests.UseCases;
using KungFood.Kitchen;
using KungFood.Testing;

namespace KungFood.Integration.Tests.CookbookSharing;

/// <summary>Household B saving a copy of A's shared recipe (issue 368); C is a stranger.</summary>
public class SavingACopyOfASharedRecipe
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private async Task<(Cookbook Cookbook, Recipe Pie)> ShareCookbookAsync(
        Caller a,
        Caller b,
        CookbookShareRole role = CookbookShareRole.Viewer
    )
    {
        var cookbook = await App.MakeCookbook(a, "Weeknights");
        var created = (
            await App.Send<Result<Recipe>>(
                new CreateRecipe(
                    a,
                    "Pie",
                    [
                        new IngredientGroupInput(
                            null,
                            [new IngredientLineInput("2 cups flour", 2, 1, "cup", "flour", null)]
                        ),
                    ],
                    [new StepGroupInput(null, [new StepInput("Bake it.")])],
                    Facts: new RecipeFactsInput(
                        Notes: ["Serve warm."],
                        PrepMinutes: 10,
                        Tags: ["dessert"]
                    ),
                    Provenance: new RecipeProvenance(
                        new Uri("https://example.com/pie"),
                        ExtractionSource.JsonLd,
                        null,
                        DateTimeOffset.UtcNow,
                        1
                    )
                )
            )
        ).Value;
        var pie = (
            await App.Send<Result<Recipe>>(
                new UpdateRecipe(
                    a,
                    created.Id,
                    created.Version,
                    "Apple pie",
                    [
                        new IngredientGroupInput(
                            null,
                            [new IngredientLineInput("2 cups flour", 2, 1, "cup", "flour", null)],
                            created.IngredientGroups[0].Id
                        ),
                    ],
                    [
                        new StepGroupInput(
                            null,
                            [new StepInput("Bake it.", created.StepGroups[0].Steps[0].Id)],
                            created.StepGroups[0].Id
                        ),
                    ],
                    new RecipeFactsInput(Notes: ["Serve warm."], PrepMinutes: 10, Tags: ["dessert"])
                )
            )
        ).Value;
        await App.Add(a, cookbook, pie);
        await App.AcceptAsync(b, await App.LinkAsync(a, cookbook, role));
        return (cookbook, pie);
    }

    private Task<Result<Recipe>> CopyAsync(Caller reader, Cookbook cookbook, Guid recipeId) =>
        App.Send<Result<Recipe>>(new SaveCopyOfSharedRecipe(reader, cookbook.Id, recipeId));

    private async Task<Recipe> ReadAsync(Caller who, Guid id) =>
        (await App.Send<Result<Recipe>>(new GetRecipe(who, id))).Value;

    private async Task<Recipe> WithPhotoAsync(Caller owner, Recipe recipe, byte[] picture)
    {
        await App.Send<Result<RecipePhoto>>(new AddRecipePhoto(owner, recipe.Id, picture));
        await Eventually.MustHoldAsync(
            async () =>
                (await ReadAsync(owner, recipe.Id)).Photo
                    is { State: not RecipePhotoState.Processing },
            "the photo to be made"
        );
        return await ReadAsync(owner, recipe.Id);
    }

    [Test]
    public async Task One_B_saves_a_copy_with_the_same_content_at_version_one_saved_by_the_person_in_B()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var (cookbook, pie) = await ShareCookbookAsync(a, b);

        var saved = await CopyAsync(b, cookbook, pie.Id);
        var copy = await ReadAsync(b, saved.Value.Id);

        await Assert.That(saved.IsSuccess).IsTrue();
        await Assert.That(copy.Id).IsNotEqualTo(pie.Id);
        await Assert.That(copy.Title).IsEqualTo("Apple pie");
        await Assert.That(copy.Version).IsEqualTo(1);
        await Assert.That(copy.PrepMinutes).IsEqualTo(10);
        await Assert.That(copy.Notes).IsEquivalentTo(["Serve warm."]);
        await Assert.That(copy.IngredientGroups[0].Lines[0].Text).IsEqualTo("2 cups flour");
        await Assert
            .That(copy.IngredientGroups[0].Lines[0].Quantity)
            .IsEqualTo(Quantity.Exact(2, Unit.Cup));
        await Assert.That(copy.StepGroups[0].Steps[0].Text).IsEqualTo("Bake it.");
        await Assert.That(copy.Provenance!.SourceUrl).IsEqualTo(new Uri("https://example.com/pie"));
        await Assert.That(copy.Tags).IsEmpty();
        await Assert.That(copy.CopiedFrom!.HouseholdName).IsEqualTo("A");
        await Assert.That(copy.CopiedFrom.CookbookId).IsEqualTo(cookbook.Id);
        await Assert.That(copy.CopiedFrom.RecipeId).IsEqualTo(pie.Id);
        await Assert.That(copy.CopiedFrom.Version).IsEqualTo(2);
        var history = (
            await App.Send<Result<IReadOnlyList<RecipeVersionListing>>>(
                new ListRecipeVersions(b, copy.Id)
            )
        ).Value;
        await Assert.That(history.Single().SavedBy).IsEqualTo(b.AccountId);
    }

    [Test]
    public async Task Three_Changing_the_original_leaves_the_copy_and_changing_the_copy_leaves_the_original()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var (cookbook, pie) = await ShareCookbookAsync(a, b);
        var copy = (await CopyAsync(b, cookbook, pie.Id)).Value;

        await App.Send<Result<Recipe>>(
            new UpdateRecipe(a, pie.Id, pie.Version, "Cherry pie", [], [])
        );
        var untouched = await ReadAsync(b, copy.Id);
        await App.Send<Result<Recipe>>(
            new UpdateRecipe(b, copy.Id, copy.Version, "Plum pie", [], [])
        );

        await Assert.That(untouched.Title).IsEqualTo("Apple pie");
        await Assert.That((await ReadAsync(a, pie.Id)).Title).IsEqualTo("Cherry pie");
        await Assert.That((await ReadAsync(b, copy.Id)).Title).IsEqualTo("Plum pie");
    }

    [Test]
    public async Task Six_The_copy_gets_a_photo_of_its_own_made_from_the_largest_webp_size_and_keeps_it()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var (cookbook, pie) = await ShareCookbookAsync(a, b);
        var uploaded = GeneratedPictures.CreatePng(700, 500);
        var original = await WithPhotoAsync(a, pie, uploaded);
        var largest = original
            .Photo!.Variants.Where(v => v.Format == PhotoVariantFormat.WebP)
            .MaxBy(v => v.Edge)!;
        var largestBytes = (
            await App.Send<Result<KungFood.Domain.Blobs.Blob>>(
                new GetRecipePhotoImage(a, pie.Id, largest.Name)
            )
        )
            .Value
            .Content;

        var copy = (await CopyAsync(b, cookbook, pie.Id)).Value;
        await Eventually.MustHoldAsync(
            async () => (await ReadAsync(b, copy.Id)).Photo is { State: RecipePhotoState.Ready },
            "the copy's photo to be made"
        );
        var photo = (await ReadAsync(b, copy.Id)).Photo!;
        var stored = await App.Blobs.ReadAsync(b.HouseholdId, photo.Original);
        await App.Send<Result>(new RemoveRecipePhoto(a, pie.Id));

        await Assert.That(photo.Id).IsNotEqualTo(original.Photo.Id);
        await Assert.That(photo.AddedBy).IsEqualTo(b.AccountId);
        await Assert.That(photo.Format).IsEqualTo(ImageFormat.WebP);
        await Assert.That((photo.Width, photo.Height)).IsEqualTo((largest.Width, largest.Height));
        await Assert.That(stored!.Content).IsEquivalentTo(largestBytes);
        await Assert.That(stored.Content).IsNotEquivalentTo(uploaded);
        await Assert
            .That((await ReadAsync(b, copy.Id)).Photo!.State)
            .IsEqualTo(RecipePhotoState.Ready);
        await Assert
            .That(
                (
                    await App.Send<Result<KungFood.Domain.Blobs.Blob>>(
                        new GetRecipePhotoImage(b, copy.Id, "320.webp")
                    )
                ).IsSuccess
            )
            .IsTrue();
    }

    [Test]
    public async Task Seven_A_photo_that_failed_is_not_copied()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var (cookbook, pie) = await ShareCookbookAsync(a, b);
        var picture = GeneratedPictures.CreatePng(700, 500);
        App.Images.GetScript(picture).VariantRefusal = ImageRefusal.Damaged;
        var failed = await WithPhotoAsync(a, pie, picture);

        var copy = (await CopyAsync(b, cookbook, pie.Id)).Value;

        await Assert.That(failed.Photo!.State).IsEqualTo(RecipePhotoState.Failed);
        await Assert.That((await ReadAsync(b, copy.Id)).Photo).IsNull();
        await Assert.That(App.Blobs.CountStores(b.HouseholdId)).IsEqualTo(0);
    }

    [Test]
    public async Task A_blob_store_that_fails_leaves_no_recipe_behind()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var (cookbook, pie) = await ShareCookbookAsync(a, b);
        await WithPhotoAsync(a, pie, GeneratedPictures.CreatePng(700, 500));
        App.Blobs.FailStoresAfter(b.HouseholdId, 0);

        Func<Task> save = async () => await CopyAsync(b, cookbook, pie.Id);

        await Assert.That(save).Throws<Exception>();
        await Assert
            .That((await App.Send<Result<IReadOnlyList<RecipeListing>>>(new ListRecipes(b))).Value)
            .IsEmpty();
    }

    [Test]
    [Arguments(false)]
    [Arguments(true)]
    public async Task Eight_The_copy_and_its_attribution_stay_when_the_share_ends_or_the_original_goes(
        bool originalDeleted
    )
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var (cookbook, pie) = await ShareCookbookAsync(a, b);
        var copy = (await CopyAsync(b, cookbook, pie.Id)).Value;

        if (originalDeleted)
            await App.Send<Result>(new DeleteRecipe(a, pie.Id));
        else
        {
            var share = (await App.ListSharesAsync(a, cookbook)).Single();
            await App.Send<Result>(new EndCookbookShare(a, cookbook.Id, share.Id));
        }

        var kept = await ReadAsync(b, copy.Id);
        var original = await App.Send<Result<Recipe>>(new GetSharedRecipe(b, cookbook.Id, pie.Id));
        await Assert.That(kept.Title).IsEqualTo("Apple pie");
        await Assert.That(kept.CopiedFrom!.HouseholdName).IsEqualTo("A");
        await Assert.That(original.IsFailed).IsTrue();
    }

    [Test]
    public async Task Nine_Editing_the_copy_restoring_a_version_or_renaming_a_tag_leaves_its_attribution()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var (cookbook, pie) = await ShareCookbookAsync(a, b);
        var copy = (await CopyAsync(b, cookbook, pie.Id)).Value;
        var expected = copy.CopiedFrom;

        var edited = (
            await App.Send<Result<Recipe>>(
                new UpdateRecipe(
                    b,
                    copy.Id,
                    copy.Version,
                    "Plum pie",
                    [],
                    [],
                    new RecipeFactsInput(Tags: ["pudding"])
                )
            )
        ).Value;
        var afterEdit = (await ReadAsync(b, copy.Id)).CopiedFrom;
        await App.Send<Result<RecipeTagCount>>(new RenameTag(b, "pudding", "sweet"));
        var afterRename = (await ReadAsync(b, copy.Id)).CopiedFrom;
        var restored = await App.Send<Result<Recipe>>(
            new RestoreRecipeVersion(b, copy.Id, 1, (await ReadAsync(b, copy.Id)).Version)
        );

        await Assert.That(edited.Version).IsEqualTo(2);
        await Assert.That(afterEdit).IsEqualTo(expected);
        await Assert.That(afterRename).IsEqualTo(expected);
        await Assert.That(restored.IsSuccess).IsTrue();
        await Assert.That(restored.Value.CopiedFrom).IsEqualTo(expected);
        await Assert.That((await ReadAsync(b, copy.Id)).CopiedFrom).IsEqualTo(expected);
    }

    [Test]
    public async Task Ten_A_cookbook_not_shared_or_a_recipe_not_in_it_is_not_found_and_nothing_is_saved()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var c = await App.CreateHouseholdAsync();
        var (cookbook, pie) = await ShareCookbookAsync(a, b);
        var outside = await App.MakeRecipe(a, "Soup");

        var notShared = await CopyAsync(c, cookbook, pie.Id);
        var notInIt = await CopyAsync(b, cookbook, outside.Id);

        await Assert.That(notShared.HasError<NoSuchCookbook>()).IsTrue();
        await Assert.That(notInIt.HasError<NoSuchRecipe>()).IsTrue();
        foreach (var household in new[] { b, c })
            await Assert
                .That(
                    (
                        await App.Send<Result<IReadOnlyList<RecipeListing>>>(
                            new ListRecipes(household)
                        )
                    ).Value
                )
                .IsEmpty();
    }

    [Test]
    public async Task Thirteen_A_household_that_may_edit_the_cookbook_can_save_a_copy_as_one_that_may_only_read()
    {
        var (a, b) = await App.CreateTwoHouseholdsAsync();
        var (cookbook, pie) = await ShareCookbookAsync(a, b, CookbookShareRole.Editor);

        var saved = await CopyAsync(b, cookbook, pie.Id);

        await Assert.That(saved.IsSuccess).IsTrue();
    }
}
