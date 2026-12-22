using FluentResults;
using KungFood.Application.RecipePhotos;
using KungFood.Application.Recipes;
using KungFood.Domain.RecipePhotos;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.UseCases;
using KungFood.Repositories;
using KungFood.Testing;

namespace KungFood.Integration.Tests.RecipePhotos;

public class RecipePhotosAndTheirRecipe
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private static byte[] CreateLargePicture() => GeneratedPictures.CreatePng(1921, 1081);

    [Test]
    public async Task Deleting_the_recipe_removes_its_photo_original_and_variants()
    {
        var photos = await PhotoWorld.StartAsync(App);
        await photos.AddAsync(CreateLargePicture());
        await photos.WaitUntilSettledAsync();
        await Assert.That(photos.Blobs).IsEqualTo(9);

        var deleted = await App.Send<Result>(new DeleteRecipe(photos.Sam, photos.Recipe.Id));

        await Assert.That(deleted.IsSuccess).IsTrue();
        await Assert.That(await photos.WaitForBlobCountAsync(0)).IsTrue();
        var read = await App.Send<Result<Recipe>>(new GetRecipe(photos.Sam, photos.Recipe.Id));
        await Assert.That(read.HasError<NoSuchRecipe>()).IsTrue();
    }

    [Test]
    public async Task Deleting_a_recipe_without_a_photo_leaves_other_recipes_photos_alone()
    {
        var photos = await PhotoWorld.StartAsync(App);
        await photos.AddAsync(CreateLargePicture());
        await photos.WaitUntilSettledAsync();
        var other = (
            await App.Send<Result<Recipe>>(new CreateRecipe(photos.Sam, "Toast", [], []))
        ).Value;

        await App.Send<Result>(new DeleteRecipe(photos.Sam, other.Id));

        await Assert.That(photos.Blobs).IsEqualTo(9);
        await Assert.That((await photos.ReadAsync()).Photo).IsNotNull();
    }

    [Test]
    public async Task Restoring_an_old_version_and_saving_a_new_one_leave_the_photo_as_it_is()
    {
        var photos = await PhotoWorld.StartAsync(App);
        await photos.AddAsync(CreateLargePicture());
        var ready = await photos.WaitUntilSettledAsync();
        var updated = (
            await App.Send<Result<Recipe>>(
                new UpdateRecipe(photos.Sam, photos.Recipe.Id, 1, "Omelette 2", [], [])
            )
        ).Value;

        var restored = (
            await App.Send<Result<Recipe>>(
                new RestoreRecipeVersion(photos.Sam, photos.Recipe.Id, 1, updated.Version)
            )
        ).Value;

        await Assert.That(updated.Photo!.Id).IsEqualTo(ready.Id);
        await Assert.That(restored.Version).IsEqualTo(3);
        await Assert.That(restored.Title).IsEqualTo("Omelette");
        await Assert.That(restored.Photo!.Id).IsEqualTo(ready.Id);
        await Assert.That((await photos.ReadAsync()).Photo!.Variants.Count).IsEqualTo(8);
        await Assert.That(photos.Blobs).IsEqualTo(9);
    }

    [Test]
    public async Task A_version_of_the_recipe_carries_no_photo()
    {
        var photos = await PhotoWorld.StartAsync(App);
        await photos.AddAsync(CreateLargePicture());
        await photos.WaitUntilSettledAsync();

        var version = await App.UsePortAsync<IRecipeRepository, Recipe?>(recipes =>
            recipes.FindVersionAsync(photos.Sam.HouseholdId, photos.Recipe.Id, 1)
        );

        await Assert.That(version).IsNotNull();
        await Assert.That(version!.Photo).IsNull();
    }

    [Test]
    public async Task The_list_shows_each_recipes_photo_and_none_for_a_recipe_without_one()
    {
        var photos = await PhotoWorld.StartAsync(App);
        var toast = (
            await App.Send<Result<Recipe>>(new CreateRecipe(photos.Sam, "Toast", [], []))
        ).Value;
        await photos.AddAsync(CreateLargePicture());
        var ready = await photos.WaitUntilSettledAsync();

        var listed = (
            await App.Send<Result<IReadOnlyList<RecipeListing>>>(new ListRecipes(photos.Sam))
        ).Value;

        await Assert
            .That(listed.Single(r => r.Id == photos.Recipe.Id).Photo!.Id)
            .IsEqualTo(ready.Id);
        await Assert.That(listed.Single(r => r.Id == toast.Id).Photo).IsNull();
    }

    [Test]
    public async Task A_recipe_without_a_photo_reads_with_none()
    {
        var photos = await PhotoWorld.StartAsync(App);

        await Assert.That((await photos.ReadAsync()).Photo).IsNull();
    }

    [Test]
    public async Task A_variant_is_read_by_its_token_with_its_content_type()
    {
        var photos = await PhotoWorld.StartAsync(App);
        await photos.AddAsync(CreateLargePicture());
        await photos.WaitUntilSettledAsync();

        var avif = await photos.ReadImageAsync("640.avif");
        var webp = await photos.ReadImageAsync("1920.webp");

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
        var photos = await PhotoWorld.StartAsync(App);
        await photos.AddAsync(CreateLargePicture());
        await photos.WaitUntilSettledAsync();

        var read = await photos.ReadImageAsync(token);

        await Assert.That(read.HasError<NoSuchRecipePhoto>()).IsTrue();
    }

    [Test]
    public async Task A_width_the_picture_was_too_small_for_is_not_found()
    {
        var photos = await PhotoWorld.StartAsync(App);
        await photos.AddAsync(GeneratedPictures.CreatePng(200, 100));
        await photos.WaitUntilSettledAsync();

        await Assert.That((await photos.ReadImageAsync("320.avif")).IsSuccess).IsTrue();
        await Assert
            .That((await photos.ReadImageAsync("640.avif")).HasError<NoSuchRecipePhoto>())
            .IsTrue();
    }

    [Test]
    public async Task A_photo_still_processing_or_failed_has_no_image_to_read()
    {
        var photos = await PhotoWorld.StartAsync(App);
        var picture = GeneratedPictures.CreatePng(400, 300);
        App.Images.GetScript(picture).VariantRefusal = KungFood.Domain.Images.ImageRefusal.Damaged;
        await photos.AddAsync(picture);
        var failed = await photos.WaitUntilSettledAsync();

        var read = await photos.ReadImageAsync("320.avif");

        await Assert.That(failed.State).IsEqualTo(RecipePhotoState.Failed);
        await Assert.That(read.HasError<NoSuchRecipePhoto>()).IsTrue();
    }
}
