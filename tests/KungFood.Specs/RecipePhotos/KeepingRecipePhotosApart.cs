using FluentResults;
using KungFood.Application.RecipePhotos;
using KungFood.Application.Recipes;
using KungFood.Domain.Recipes;
using KungFood.Specs.Eaters;

namespace KungFood.Specs.RecipePhotos;

public class KeepingRecipePhotosApart
{
    private static async Task<SignedUpAccount> AlexAsync(PhotosSystem photos) =>
        await SignedUpAccount.RegisterAsync(photos.System, "alex@example.com", "Alex");

    [Test]
    public async Task A_member_of_another_household_cannot_add_a_photo_to_the_recipe()
    {
        await using var photos = await PhotosSystem.StartAsync();
        var alex = await AlexAsync(photos);

        var added = await photos.AddAsync(alex.Caller);

        await Assert.That(added.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(photos.Blobs.Count).IsEqualTo(0);
        await Assert.That((await photos.ReadAsync()).Photo).IsNull();
    }

    [Test]
    public async Task A_member_of_another_household_cannot_read_replace_or_remove_the_photo()
    {
        await using var photos = await PhotosSystem.StartAsync();
        await photos.AddAsync();
        var ready = await photos.SettledAsync();
        var alex = await AlexAsync(photos);

        var read = await photos.System.Send<Result<Recipe>>(
            new GetRecipe(alex.Caller, photos.Recipe.Id)
        );
        var image = await photos.ImageAsync("640.avif", alex.Caller);
        var replaced = await photos.AddAsync(alex.Caller);
        var removed = await photos.RemoveAsync(alex.Caller);
        var listed = (
            await photos.System.Send<Result<IReadOnlyList<RecipeListing>>>(
                new ListRecipes(alex.Caller)
            )
        ).Value;

        await Assert.That(read.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(image.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(replaced.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(removed.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(listed).IsEmpty();
        await Assert.That((await photos.ReadAsync()).Photo!.Id).IsEqualTo(ready.Id);
        await Assert.That(photos.Blobs.Count).IsEqualTo(9);
    }

    [Test]
    public async Task Another_households_photo_is_refused_the_same_way_as_a_recipe_that_does_not_exist()
    {
        await using var photos = await PhotosSystem.StartAsync();
        await photos.AddAsync();
        await photos.SettledAsync();
        var alex = await AlexAsync(photos);

        var someoneElses = await photos.ImageAsync("640.avif", alex.Caller);
        var missing = await photos.ImageAsync("640.avif", alex.Caller, Guid.NewGuid());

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
        await using var photos = await PhotosSystem.StartAsync();
        await photos.AddAsync();
        var ready = await photos.SettledAsync();
        var alex = await AlexAsync(photos);
        var requests = photos.Images.Requests.Count;

        await photos.System.Send(new MakePhotoVariants(alex.Caller, photos.Recipe.Id, ready.Id));

        await Assert.That(photos.Images.Requests.Count).IsEqualTo(requests);
        await Assert.That(photos.Blobs.Count).IsEqualTo(9);
    }
}
