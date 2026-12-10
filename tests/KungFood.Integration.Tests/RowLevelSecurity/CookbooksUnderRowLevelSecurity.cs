using KungFood.Domain.Cookbooks;
using KungFood.Domain.Recipes;
using KungFood.Repositories;
using Microsoft.Extensions.DependencyInjection;

namespace KungFood.Integration.Tests.RowLevelSecurity;

public class CookbooksUnderRowLevelSecurity
{
    private static readonly DateTimeOffset Saved = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);

    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task A_cookbook_keeps_its_recipes_in_the_order_they_were_added_and_set()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var recipes = scope.ServiceProvider.GetRequiredService<IRecipeRepository>();
        var cookbooks = scope.ServiceProvider.GetRequiredService<ICookbookRepository>();
        var (first, second, third) = (Soup("First"), Soup("Second"), Soup("Third"));
        foreach (var recipe in new[] { first, second, third })
            await recipes.AddAsync(seeded.HouseholdA, recipe, seeded.AccountA);
        var cookbook = Book("Weeknights");
        await cookbooks.AddAsync(seeded.HouseholdA, cookbook);

        await cookbooks.AddRecipeAsync(seeded.HouseholdA, cookbook.Id, second.Id, Saved);
        await cookbooks.AddRecipeAsync(seeded.HouseholdA, cookbook.Id, first.Id, Saved);
        await cookbooks.AddRecipeAsync(seeded.HouseholdA, cookbook.Id, third.Id, Saved);
        await cookbooks.AddRecipeAsync(seeded.HouseholdA, cookbook.Id, first.Id, Saved);

        await Assert
            .That(
                (
                    await cookbooks.FindAsync(seeded.HouseholdA, cookbook.Id)
                )!.RecipeIds.SequenceEqual([second.Id, first.Id, third.Id])
            )
            .IsTrue();

        await cookbooks.SetOrderAsync(
            seeded.HouseholdA,
            cookbook.Id,
            [third.Id, second.Id, first.Id],
            Saved.AddMinutes(1)
        );
        await cookbooks.RemoveRecipeAsync(
            seeded.HouseholdA,
            cookbook.Id,
            second.Id,
            Saved.AddMinutes(2)
        );

        var read = await cookbooks.FindAsync(seeded.HouseholdA, cookbook.Id);
        await Assert.That(read!.RecipeIds.SequenceEqual([third.Id, first.Id])).IsTrue();
        await using var admin = await Databases.Open(System, Databases.AdminResource);
        await Assert
            .That(
                await Databases.Scalar<int>(
                    admin,
                    "SELECT max(\"Position\") FROM \"CookbookRecipes\" WHERE \"CookbookId\" = @id",
                    ("id", cookbook.Id)
                )
            )
            .IsEqualTo(1);
        var listed = await cookbooks.ListAsync(seeded.HouseholdA);
        await Assert.That(listed.Single(c => c.Id == cookbook.Id).RecipeCount).IsEqualTo(2);
        var of = await cookbooks.ListForRecipeAsync(seeded.HouseholdA, first.Id);
        await Assert.That(of.Select(c => c.Id)).IsEquivalentTo([cookbook.Id]);
    }

    [Test]
    public async Task Another_household_sees_none_of_it_and_cannot_change_it()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var recipes = scope.ServiceProvider.GetRequiredService<IRecipeRepository>();
        var cookbooks = scope.ServiceProvider.GetRequiredService<ICookbookRepository>();
        var recipe = Soup("Soup");
        await recipes.AddAsync(seeded.HouseholdA, recipe, seeded.AccountA);
        var cookbook = Book("Weeknights");
        await cookbooks.AddAsync(seeded.HouseholdA, cookbook);
        await cookbooks.AddRecipeAsync(seeded.HouseholdA, cookbook.Id, recipe.Id, Saved);

        await cookbooks.AddRecipeAsync(seeded.HouseholdB, cookbook.Id, recipe.Id, Saved);
        var removed = await cookbooks.RemoveAsync(seeded.HouseholdB, cookbook.Id);
        var renamed = await cookbooks.UpdateDetailsAsync(
            seeded.HouseholdB,
            cookbook with
            {
                Name = "Stolen",
            }
        );

        await Assert.That(await cookbooks.FindAsync(seeded.HouseholdB, cookbook.Id)).IsNull();
        await Assert.That(await cookbooks.ListAsync(seeded.HouseholdB)).IsEmpty();
        await Assert
            .That(await cookbooks.ListForRecipeAsync(seeded.HouseholdB, recipe.Id))
            .IsEmpty();
        await Assert.That(removed).IsFalse();
        await Assert.That(renamed).IsFalse();
        var kept = await cookbooks.FindAsync(seeded.HouseholdA, cookbook.Id);
        await Assert.That(kept!.Name).IsEqualTo("Weeknights");
        await Assert.That(kept.RecipeIds).IsEquivalentTo([recipe.Id]);
        await using var app = await Databases.Open(System, Databases.AppResource);
        await Assert
            .That(await Databases.Scalar<long>(app, "SELECT count(*) FROM \"Cookbooks\""))
            .IsEqualTo(0L);
        await Assert
            .That(await Databases.Scalar<long>(app, "SELECT count(*) FROM \"CookbookRecipes\""))
            .IsEqualTo(0L);
    }

    [Test]
    public async Task Two_cookbooks_of_a_household_cannot_share_a_name_key_but_two_households_can()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var cookbooks = scope.ServiceProvider.GetRequiredService<ICookbookRepository>();
        var first = Book("Café Nights");
        var sameKey = Book("cafe  nights");
        var other = Book("Sundays");
        await cookbooks.AddAsync(seeded.HouseholdA, first);
        await cookbooks.AddAsync(seeded.HouseholdA, other);

        var added = await cookbooks.AddAsync(seeded.HouseholdA, sameKey);
        var addedElsewhere = await cookbooks.AddAsync(seeded.HouseholdB, sameKey);
        var renamed = await cookbooks.UpdateDetailsAsync(
            seeded.HouseholdA,
            other with
            {
                Name = "CAFE nights",
            }
        );

        await Assert.That(added).IsFalse();
        await Assert.That(addedElsewhere).IsTrue();
        await Assert.That(renamed).IsFalse();
        await Assert
            .That((await cookbooks.ListAsync(seeded.HouseholdA)).Select(c => c.Name))
            .IsEquivalentTo(["Café Nights", "Sundays"]);
        await Assert
            .That(await cookbooks.FindIdByNameKeyAsync(seeded.HouseholdA, first.NameKey))
            .IsEqualTo(first.Id);
    }

    [Test]
    public async Task Removing_a_recipe_takes_it_out_of_every_cookbook_and_removing_a_cookbook_keeps_its_recipes()
    {
        var seeded = await Databases.SeedTwoHouseholds(System);
        await using var services = await ApplicationHost.Build(System);
        await using var scope = services.CreateAsyncScope();
        var recipes = scope.ServiceProvider.GetRequiredService<IRecipeRepository>();
        var cookbooks = scope.ServiceProvider.GetRequiredService<ICookbookRepository>();
        var (gone, kept) = (Soup("Gone"), Soup("Kept"));
        await recipes.AddAsync(seeded.HouseholdA, gone, seeded.AccountA);
        await recipes.AddAsync(seeded.HouseholdA, kept, seeded.AccountA);
        var (weeknights, sundays) = (Book("Weeknights"), Book("Sundays"));
        await cookbooks.AddAsync(seeded.HouseholdA, weeknights);
        await cookbooks.AddAsync(seeded.HouseholdA, sundays);
        foreach (var cookbook in new[] { weeknights, sundays })
        {
            await cookbooks.AddRecipeAsync(seeded.HouseholdA, cookbook.Id, gone.Id, Saved);
            await cookbooks.AddRecipeAsync(seeded.HouseholdA, cookbook.Id, kept.Id, Saved);
        }

        await recipes.RemoveAsync(seeded.HouseholdA, gone.Id);

        foreach (var cookbook in new[] { weeknights, sundays })
            await Assert
                .That((await cookbooks.FindAsync(seeded.HouseholdA, cookbook.Id))!.RecipeIds)
                .IsEquivalentTo([kept.Id]);
        await using var admin = await Databases.Open(System, Databases.AdminResource);
        await Assert
            .That(
                await Databases.Scalar<long>(
                    admin,
                    "SELECT count(*) FROM \"CookbookRecipes\" WHERE \"RecipeId\" = @id",
                    ("id", gone.Id)
                )
            )
            .IsEqualTo(0L);

        var removed = await cookbooks.RemoveAsync(seeded.HouseholdA, weeknights.Id);

        await Assert.That(removed).IsTrue();
        await Assert.That(await cookbooks.FindAsync(seeded.HouseholdA, weeknights.Id)).IsNull();
        await Assert.That(await recipes.FindAsync(seeded.HouseholdA, kept.Id)).IsNotNull();
        await Assert
            .That(
                await Databases.Scalar<long>(
                    admin,
                    "SELECT count(*) FROM \"CookbookRecipes\" WHERE \"CookbookId\" = @id",
                    ("id", weeknights.Id)
                )
            )
            .IsEqualTo(0L);
        await Assert
            .That((await cookbooks.FindAsync(seeded.HouseholdA, sundays.Id))!.RecipeIds)
            .IsEquivalentTo([kept.Id]);
    }

    private static Cookbook Book(string name) => new(Guid.NewGuid(), name, null, Saved, Saved, []);

    private static Recipe Soup(string title)
    {
        var line = new IngredientLine(Guid.NewGuid(), "water", null, "water", null);
        return new Recipe(
            Guid.NewGuid(),
            title,
            [new IngredientGroup(Guid.NewGuid(), null, [line])],
            [
                new StepGroup(
                    Guid.NewGuid(),
                    null,
                    [new Step(Guid.NewGuid(), "Boil the water.", [])]
                ),
            ],
            Saved,
            Saved,
            1
        );
    }
}
