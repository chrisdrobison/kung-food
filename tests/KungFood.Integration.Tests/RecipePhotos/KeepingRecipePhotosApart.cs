using FluentResults;
using KungFood.Application.RecipePhotos;
using KungFood.Application.Recipes;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.UseCases;
using KungFood.Testing;

namespace KungFood.Integration.Tests.RecipePhotos;

public class KeepingRecipePhotosApart
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    /// <summary>Seeds the owner's recipe and a member of another household.</summary>
    private async Task<(PhotoWorld Photos, KungFood.Domain.Households.Caller Alex)> StartAsync()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        var recipe = (
            await App.Send<Result<Recipe>>(new CreateRecipe(sam, "Omelette", [], []))
        ).Value;
        return (new PhotoWorld(App, sam, recipe), alex);
    }

    [Test]
    public async Task A_member_of_another_household_cannot_add_a_photo_to_the_recipe()
    {
        var (photos, alex) = await StartAsync();

        var added = await photos.AddAsync(GeneratedPictures.CreatePng(900, 600), alex);

        await Assert.That(added.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(photos.Blobs).IsEqualTo(0);
        await Assert.That(App.Blobs.CountHeldBlobs(alex.HouseholdId)).IsEqualTo(0);
        await Assert.That((await photos.ReadAsync()).Photo).IsNull();
    }

    [Test]
    public async Task A_member_of_another_household_cannot_read_replace_or_remove_the_photo()
    {
        var (photos, alex) = await StartAsync();
        await photos.AddAsync(GeneratedPictures.CreatePng(1921, 1081));
        var ready = await photos.WaitUntilSettledAsync();

        var read = await App.Send<Result<Recipe>>(new GetRecipe(alex, photos.Recipe.Id));
        var image = await photos.ReadImageAsync("640.avif", alex);
        var replaced = await photos.AddAsync(GeneratedPictures.CreatePng(900, 600), alex);
        var removed = await photos.RemoveAsync(alex);
        var listed = (
            await App.Send<Result<IReadOnlyList<RecipeListing>>>(new ListRecipes(alex))
        ).Value;

        await Assert.That(read.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(image.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(replaced.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(removed.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(listed).IsEmpty();
        await Assert.That((await photos.ReadAsync()).Photo!.Id).IsEqualTo(ready.Id);
        await Assert.That(photos.Blobs).IsEqualTo(9);
    }

    [Test]
    public async Task Another_households_photo_is_refused_the_same_way_as_a_recipe_that_does_not_exist()
    {
        var (photos, alex) = await StartAsync();
        await photos.AddAsync(GeneratedPictures.CreatePng(1921, 1081));
        await photos.WaitUntilSettledAsync();

        var someoneElses = await photos.ReadImageAsync("640.avif", alex);
        var missing = await photos.ReadImageAsync("640.avif", alex, Guid.NewGuid());

        await Assert
            .That(missing.Errors.Single().GetType())
            .IsEqualTo(someoneElses.Errors.Single().GetType());
        await Assert
            .That(missing.Errors.Single().Message)
            .IsEqualTo(someoneElses.Errors.Single().Message);
    }

    [Test]
    public async Task The_background_steps_name_a_household_so_another_one_cannot_reach_a_photo_through_them()
    {
        var (photos, alex) = await StartAsync();
        var picture = GeneratedPictures.CreatePng(1921, 1081);
        await photos.AddAsync(picture);
        var ready = await photos.WaitUntilSettledAsync();
        var requests = App.Images.GetScript(picture).Requests.Count;

        await App.Send(new MakePhotoVariants(alex, photos.Recipe.Id, ready.Id));

        await Assert.That(App.Images.GetScript(picture).Requests.Count).IsEqualTo(requests);
        await Assert.That(photos.Blobs).IsEqualTo(9);
    }
}
