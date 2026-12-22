using KungFood.Domain.RecipePhotos;
using KungFood.Integration.Tests.UseCases;
using KungFood.Testing;

namespace KungFood.Integration.Tests.RecipePhotos;

public class TimingOutAPhoto
{
    [ClassDataSource<TimedUseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required TimedUseCaseSystem App { get; init; }

    [Test]
    public async Task A_photo_whose_sizes_are_not_made_in_the_time_allowed_fails_and_keeps_no_variants()
    {
        var photos = await PhotoWorld.StartAsync(App);
        var picture = GeneratedPictures.CreatePng(1921, 1081);
        App.Images.GetScript(picture).VariantTakes = Timeout.InfiniteTimeSpan;

        await photos.AddAsync(picture);
        await Assert
            .That(
                await Eventually.Is(() =>
                    Task.FromResult(App.Images.GetScript(picture).Requests.Count >= 1)
                )
            )
            .IsTrue();
        App.Timers.Pass(RecipePhotoRules.VariantsBudget);
        var failed = await photos.WaitUntilSettledAsync();

        await Assert.That(failed.State).IsEqualTo(RecipePhotoState.Failed);
        await Assert.That(failed.Failure).IsEqualTo(RecipePhotoFailure.Unavailable);
        await Assert.That(photos.Blobs).IsEqualTo(1);
    }
}
