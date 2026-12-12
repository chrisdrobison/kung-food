using FluentResults;
using KungFood.Application.RecipePhotos;
using KungFood.Application.Recipes;
using KungFood.Domain.RecipePhotos;
using KungFood.Domain.Recipes;
using KungFood.Specs.Recipes;
using KungFood.Testing;

namespace KungFood.Specs.RecipePhotos;

public class RecipePhotosAndTheirRecipe
{
    [Test]
    public async Task Deleting_the_recipe_removes_its_photo_original_and_variants()
    {
        await using var photos = await PhotosSystem.StartAsync();
        await photos.AddAsync();
        await photos.SettledAsync();
        await Assert.That(photos.Blobs.Count).IsEqualTo(9);

        var deleted = await photos.System.Send<Result>(
            new DeleteRecipe(photos.Sam.Caller, photos.Recipe.Id)
        );

        await Assert.That(deleted.IsSuccess).IsTrue();
        await AddingARecipePhoto.WaitForBlobs(photos, 0);
        var read = await photos.System.Send<Result<Recipe>>(
            new GetRecipe(photos.Sam.Caller, photos.Recipe.Id)
        );
        await Assert.That(read.HasError<NoSuchRecipe>()).IsTrue();
    }

    [Test]
    public async Task Deleting_a_recipe_without_a_photo_leaves_other_recipes_photos_alone()
    {
        await using var photos = await PhotosSystem.StartAsync();
        await photos.AddAsync();
        await photos.SettledAsync();
        var other = (
            await photos.System.Send<Result<Recipe>>(
                new CreateRecipe(photos.Sam.Caller, "Toast", [], [])
            )
        ).Value;

        await photos.System.Send<Result>(new DeleteRecipe(photos.Sam.Caller, other.Id));

        await Assert.That(photos.Blobs.Count).IsEqualTo(9);
        await Assert.That((await photos.ReadAsync()).Photo).IsNotNull();
    }

    [Test]
    public async Task Restoring_an_old_version_and_saving_a_new_one_leave_the_photo_as_it_is()
    {
        await using var photos = await PhotosSystem.StartAsync();
        await photos.AddAsync();
        var ready = await photos.SettledAsync();
        var updated = (
            await photos.System.Send<Result<Recipe>>(
                new UpdateRecipe(photos.Sam.Caller, photos.Recipe.Id, 1, "Omelette 2", [], [])
            )
        ).Value;

        var restored = (
            await photos.System.Send<Result<Recipe>>(
                new RestoreRecipeVersion(photos.Sam.Caller, photos.Recipe.Id, 1, updated.Version)
            )
        ).Value;

        await Assert.That(updated.Photo!.Id).IsEqualTo(ready.Id);
        await Assert.That(restored.Version).IsEqualTo(3);
        await Assert.That(restored.Title).IsEqualTo("Omelette");
        await Assert.That(restored.Photo!.Id).IsEqualTo(ready.Id);
        await Assert.That((await photos.ReadAsync()).Photo!.Variants.Count).IsEqualTo(8);
        await Assert.That(photos.Blobs.Count).IsEqualTo(9);
    }

    [Test]
    public async Task A_version_of_the_recipe_carries_no_photo()
    {
        await using var photos = await PhotosSystem.StartAsync();
        await photos.AddAsync();
        await photos.SettledAsync();

        var version = await photos
            .System.Fake<InMemoryRecipeRepository>()
            .FindVersionAsync(photos.Sam.Caller.HouseholdId, photos.Recipe.Id, 1);

        await Assert.That(version).IsNotNull();
        await Assert.That(version!.Photo).IsNull();
    }

    [Test]
    public async Task The_list_shows_each_recipes_photo_and_none_for_a_recipe_without_one()
    {
        await using var photos = await PhotosSystem.StartAsync();
        var toast = (
            await photos.System.Send<Result<Recipe>>(
                new CreateRecipe(photos.Sam.Caller, "Toast", [], [])
            )
        ).Value;
        await photos.AddAsync();
        var ready = await photos.SettledAsync();

        var listed = (
            await photos.System.Send<Result<IReadOnlyList<RecipeListing>>>(
                new ListRecipes(photos.Sam.Caller)
            )
        ).Value;

        await Assert
            .That(listed.Single(r => r.Id == photos.Recipe.Id).Photo!.Id)
            .IsEqualTo(ready.Id);
        await Assert.That(listed.Single(r => r.Id == toast.Id).Photo).IsNull();
    }

    [Test]
    public async Task A_recipe_without_a_photo_reads_with_none()
    {
        await using var photos = await PhotosSystem.StartAsync();

        await Assert.That((await photos.ReadAsync()).Photo).IsNull();
    }

    [Test]
    public async Task A_variant_is_read_by_its_token_with_its_content_type()
    {
        await using var photos = await PhotosSystem.StartAsync();
        await photos.AddAsync();
        await photos.SettledAsync();

        var avif = await photos.ImageAsync("640.avif");
        var webp = await photos.ImageAsync("1920.webp");

        await Assert.That(avif.Value.ContentType).IsEqualTo("image/avif");
        await Assert.That(webp.Value.ContentType).IsEqualTo("image/webp");
        await Assert.That(avif.Value.Content.Length).IsGreaterThan(0);
    }

    [Test]
    [Arguments("original")]
    [Arguments("640")]
    [Arguments("640.jpg")]
    [Arguments("100.avif")]
    [Arguments("640.avif.avif")]
    [Arguments("../640.avif")]
    [Arguments("")]
    public async Task Anything_that_is_not_a_variant_token_of_the_photo_is_not_found(string token)
    {
        await using var photos = await PhotosSystem.StartAsync();
        await photos.AddAsync();
        await photos.SettledAsync();

        var read = await photos.ImageAsync(token);

        await Assert.That(read.HasError<NoSuchRecipePhoto>()).IsTrue();
    }

    [Test]
    public async Task A_width_the_picture_was_too_small_for_is_not_found()
    {
        await using var photos = await PhotosSystem.StartAsync(
            facts: new KungFood.Domain.Images.ImageFacts(
                KungFood.Domain.Images.ImageFormat.Png,
                200,
                100,
                KungFood.Domain.Images.ImageOrientation.TopLeft
            )
        );
        await photos.AddAsync();
        await photos.SettledAsync();

        await Assert.That((await photos.ImageAsync("320.avif")).IsSuccess).IsTrue();
        await Assert
            .That((await photos.ImageAsync("640.avif")).HasError<NoSuchRecipePhoto>())
            .IsTrue();
    }

    [Test]
    public async Task A_photo_still_processing_or_failed_has_no_image_to_read()
    {
        await using var photos = await PhotosSystem.StartAsync();
        photos.Images.RefusesEverything = true;
        await photos.AddAsync();
        var failed = await photos.SettledAsync();

        var read = await photos.ImageAsync("320.avif");

        await Assert.That(failed.State).IsEqualTo(RecipePhotoState.Failed);
        await Assert.That(read.HasError<NoSuchRecipePhoto>()).IsTrue();
    }
}
