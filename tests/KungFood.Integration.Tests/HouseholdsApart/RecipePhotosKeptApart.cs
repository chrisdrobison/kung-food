using KungFood.Domain.Blobs;
using KungFood.Domain.Images;
using KungFood.Domain.RecipePhotos;
using KungFood.Domain.Recipes;
using KungFood.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace KungFood.Integration.Tests.HouseholdsApart;

public class RecipePhotosKeptApart
{
    private static readonly DateTimeOffset Saved = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);

    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task A_photo_round_trips_with_its_variants_and_placeholder_through_postgres()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var (recipes, photos) = GetRepositories(scope);
        var recipe = CreateSoup();
        await recipes.AddAsync(seeded.HouseholdA, recipe, seeded.AccountA);
        var photo = CreateProcessingPhoto(recipe.Id, seeded.AccountA);
        var variants = new[]
        {
            CreatePhotoVariant(320, 241, 320, PhotoVariantFormat.Avif),
            CreatePhotoVariant(320, 241, 320, PhotoVariantFormat.WebP),
        };

        var replaced = await photos.ReplaceAsync(seeded.HouseholdA, photo);
        var ready = await photos.MarkReadyAsync(
            seeded.HouseholdA,
            photo.Id,
            "LfTI:j|cfQ|c",
            variants
        );
        var read = await photos.FindAsync(seeded.HouseholdA, recipe.Id);

        await Assert.That(replaced).IsNull();
        await Assert.That(ready).IsTrue();
        await Assert.That(read!.State).IsEqualTo(RecipePhotoState.Ready);
        await Assert.That(read.Placeholder).IsEqualTo("LfTI:j|cfQ|c");
        await Assert
            .That(read.Variants.Select(v => v.Name))
            .IsEquivalentTo(["320.avif", "320.webp"]);
        await Assert
            .That(read.Variants.Select(v => v.Blob))
            .IsEquivalentTo(variants.Select(v => v.Blob));
        await Assert.That(read.Width).IsEqualTo(1536);
        await Assert.That(read.Height).IsEqualTo(2040);
    }

    [Test]
    public async Task Another_household_neither_reads_lists_replaces_removes_nor_finishes_the_photo()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var (recipes, photos) = GetRepositories(scope);
        var recipe = CreateSoup();
        await recipes.AddAsync(seeded.HouseholdB, recipe, seeded.AccountB);
        var photo = CreateProcessingPhoto(recipe.Id, seeded.AccountB);
        await photos.ReplaceAsync(seeded.HouseholdB, photo);

        var found = await photos.FindAsync(seeded.HouseholdA, recipe.Id);
        var listed = await photos.ListAsync(seeded.HouseholdA);
        var removed = await photos.RemoveAsync(seeded.HouseholdA, recipe.Id);
        var ready = await photos.MarkReadyAsync(seeded.HouseholdA, photo.Id, "L00000", []);
        var failed = await photos.MarkFailedAsync(
            seeded.HouseholdA,
            photo.Id,
            RecipePhotoFailure.Unavailable
        );
        Func<Task> replace = () =>
            photos.ReplaceAsync(
                seeded.HouseholdA,
                CreateProcessingPhoto(recipe.Id, seeded.AccountA)
            );

        await Assert.That(found).IsNull();
        await Assert.That(listed).IsEmpty();
        await Assert.That(removed).IsNull();
        await Assert.That(ready).IsFalse();
        await Assert.That(failed).IsFalse();
        await Assert.That(replace).Throws<Exception>();
        var kept = await photos.FindAsync(seeded.HouseholdB, recipe.Id);
        await Assert.That(kept!.Id).IsEqualTo(photo.Id);
        await Assert.That(kept.State).IsEqualTo(RecipePhotoState.Processing);
    }

    [Test]
    public async Task Replacing_returns_the_photo_it_replaced_and_removing_returns_the_one_it_removed()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var (recipes, photos) = GetRepositories(scope);
        var recipe = CreateSoup();
        await recipes.AddAsync(seeded.HouseholdA, recipe, seeded.AccountA);
        var first = CreateProcessingPhoto(recipe.Id, seeded.AccountA);
        var second = CreateProcessingPhoto(recipe.Id, seeded.AccountA);

        await photos.ReplaceAsync(seeded.HouseholdA, first);
        var replaced = await photos.ReplaceAsync(seeded.HouseholdA, second);
        var staleReady = await photos.MarkReadyAsync(seeded.HouseholdA, first.Id, "L00000", []);
        var removed = await photos.RemoveAsync(seeded.HouseholdA, recipe.Id);
        var removedAgain = await photos.RemoveAsync(seeded.HouseholdA, recipe.Id);

        await Assert.That(replaced!.Id).IsEqualTo(first.Id);
        await Assert.That(replaced.Original).IsEqualTo(first.Original);
        await Assert.That(staleReady).IsFalse();
        await Assert.That(removed!.Id).IsEqualTo(second.Id);
        await Assert.That(removedAgain).IsNull();
    }

    [Test]
    public async Task Removing_the_recipe_removes_its_photo_row_and_no_other()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var (recipes, photos) = GetRepositories(scope);
        var recipe = CreateSoup();
        var kept = CreateSoup();
        await recipes.AddAsync(seeded.HouseholdA, recipe, seeded.AccountA);
        await recipes.AddAsync(seeded.HouseholdA, kept, seeded.AccountA);
        await photos.ReplaceAsync(
            seeded.HouseholdA,
            CreateProcessingPhoto(recipe.Id, seeded.AccountA)
        );
        await photos.ReplaceAsync(
            seeded.HouseholdA,
            CreateProcessingPhoto(kept.Id, seeded.AccountA)
        );

        await recipes.RemoveAsync(seeded.HouseholdA, recipe.Id);

        await using var admin = await Databases.Open(System, Databases.AdminResource);
        await Assert
            .That(
                await Databases.QueryScalarAsync<long>(
                    admin,
                    "SELECT count(*) FROM \"RecipePhotos\" WHERE \"RecipeId\" = @id",
                    ("id", recipe.Id)
                )
            )
            .IsEqualTo(0L);
        await Assert
            .That(
                await Databases.QueryScalarAsync<long>(
                    admin,
                    "SELECT count(*) FROM \"RecipePhotos\" WHERE \"RecipeId\" = @id",
                    ("id", kept.Id)
                )
            )
            .IsEqualTo(1L);
    }

    private static (IRecipeRepository Recipes, IRecipePhotoRepository Photos) GetRepositories(
        AsyncServiceScope scope
    ) =>
        (
            scope.ServiceProvider.GetRequiredService<IRecipeRepository>(),
            scope.ServiceProvider.GetRequiredService<IRecipePhotoRepository>()
        );

    private static RecipePhoto CreateProcessingPhoto(Guid recipeId, Guid addedBy) =>
        new(
            Guid.NewGuid(),
            recipeId,
            new BlobId(Guid.NewGuid()),
            ImageFormat.Jpeg,
            1536,
            2040,
            RecipePhotoState.Processing,
            addedBy,
            Saved
        );

    private static PhotoVariant CreatePhotoVariant(
        int edge,
        int width,
        int height,
        PhotoVariantFormat format
    ) => new(edge, width, height, format, new BlobId(Guid.NewGuid()), 1234);

    private static Recipe CreateSoup() =>
        new(
            Guid.NewGuid(),
            "Soup",
            [
                new IngredientGroup(
                    Guid.NewGuid(),
                    null,
                    [new IngredientLine(Guid.NewGuid(), "water", null, "water", null)]
                ),
            ],
            [new StepGroup(Guid.NewGuid(), null, [new Step(Guid.NewGuid(), "Boil.", [])])],
            Saved,
            Saved,
            1
        );
}
