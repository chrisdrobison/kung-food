using KungFood.Domain.Cookbooks;
using KungFood.Domain.RecipeComments;
using KungFood.Repositories;
using KungFood.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace KungFood.Integration.Tests.HouseholdsApart;

public class RecipeCommentsKeptApart
{
    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task A_household_never_finds_lists_or_deletes_a_comment_kept_by_another()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        var now = DateTimeOffset.UtcNow;
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var cookbooks = scope.ServiceProvider.GetRequiredService<ICookbookRepository>();
        var comments = scope.ServiceProvider.GetRequiredService<IRecipeCommentRepository>();
        var recipes = scope.ServiceProvider.GetRequiredService<IRecipeRepository>();
        var recipe = Guid.NewGuid();
        await recipes.AddAsync(
            seeded.HouseholdA,
            ContractRecipes.CreateSoup(recipe),
            seeded.AccountA
        );
        var cookbook = new Cookbook(Guid.NewGuid(), "Weeknights", null, now, now, [recipe]);
        await cookbooks.AddAsync(seeded.HouseholdA, cookbook);
        var comment = new RecipeComment(
            Guid.NewGuid(),
            cookbook.Id,
            recipe,
            "Needs salt.",
            seeded.AccountB,
            seeded.HouseholdB,
            now
        );
        await comments.AddAsync(seeded.HouseholdA, comment);

        var found = await comments.FindAsync(seeded.HouseholdB, cookbook.Id, recipe, comment.Id);
        var listed = await comments.ListAsync(seeded.HouseholdB, cookbook.Id, recipe);
        var listedForRecipe = await comments.ListForRecipeAsync(seeded.HouseholdB, recipe);
        var deleted = await comments.RemoveAsync(
            seeded.HouseholdB,
            cookbook.Id,
            recipe,
            comment.Id
        );

        await Assert.That(found).IsNull();
        await Assert.That(listed).IsEmpty();
        await Assert.That(listedForRecipe).IsEmpty();
        await Assert.That(deleted).IsFalse();
        await Assert
            .That(
                (await comments.FindAsync(seeded.HouseholdA, cookbook.Id, recipe, comment.Id))!.Text
            )
            .IsEqualTo("Needs salt.");
    }
}
