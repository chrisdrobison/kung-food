using KungFood.Domain.Cookbooks;
using KungFood.Integration.Tests.RowLevelSecurity;
using KungFood.Repositories;
using KungFood.Testing;
using Microsoft.Extensions.DependencyInjection;
using TUnit.Assertions.Enums;

namespace KungFood.Integration.Tests.Cookbooks;

// What the Postgres adapter holds to when a caller has not checked first: the handlers check before they write,
// so only a race, or the archive restorer's direct writes, reach these.
public class CookbookAdapterGuards
{
    private static readonly DateTimeOffset Created = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);

    [ClassDataSource<RunningSystem>(Shared = SharedType.PerTestSession)]
    public required RunningSystem System { get; init; }

    [Test]
    public async Task A_cookbook_added_with_recipes_keeps_them_in_the_order_given_and_its_details_as_given()
    {
        await using var host = new ContractHost(System);
        var cookbooks = await host.GetAsync<ICookbookRepository>();
        var household = await host.NewHouseholdAsync();
        var (stew, soup, bread) = (
            await RecipeAsync(host, household),
            await RecipeAsync(host, household),
            await RecipeAsync(host, household)
        );
        var book = Book("Weeknights", "", stew, soup, bread) with
        {
            UpdatedAt = Created.AddMinutes(5),
        };

        var added = await cookbooks.AddAsync(household, book);

        await Assert.That(added).IsTrue();
        var read = await cookbooks.FindAsync(household, book.Id);
        await Assert.That(read!.Description).IsEqualTo("");
        await Assert.That(read.CreatedAt).IsEqualTo(Created);
        await Assert.That(read.UpdatedAt).IsEqualTo(Created.AddMinutes(5));
        await Assert
            .That(read.RecipeIds)
            .IsEquivalentTo([stew, soup, bread], CollectionOrdering.Matching);
    }

    [Test]
    public async Task The_name_index_refuses_a_second_cookbook_with_a_taken_key_whole_and_a_rename_to_one()
    {
        await using var host = new ContractHost(System);
        var cookbooks = await host.GetAsync<ICookbookRepository>();
        var household = await host.NewHouseholdAsync();
        var other = await host.NewHouseholdAsync();
        var soup = await RecipeAsync(host, household);
        var first = Book("Café Nights");
        var sundays = Book("Sundays");
        var sameKey = Book("cafe  nights", null, soup);
        var elsewhere = Book("cafe  nights");
        await cookbooks.AddAsync(household, first);
        await cookbooks.AddAsync(household, sundays);

        var added = await cookbooks.AddAsync(household, sameKey);
        var addedElsewhere = await cookbooks.AddAsync(other, elsewhere);
        var renamed = await cookbooks.UpdateDetailsAsync(
            household,
            sundays with
            {
                Name = "CAFE nights",
            }
        );

        await Assert.That(added).IsFalse();
        await Assert.That(addedElsewhere).IsTrue();
        await Assert.That(renamed).IsFalse();
        await Assert.That(await cookbooks.FindAsync(household, sameKey.Id)).IsNull();
        await Assert.That(await cookbooks.ListForRecipeAsync(household, soup)).IsEmpty();
        await Assert
            .That((await cookbooks.ListAsync(household)).Select(c => c.Name))
            .IsEquivalentTo(["Café Nights", "Sundays"], CollectionOrdering.Matching);
        await Assert
            .That(await cookbooks.FindIdByNameKeyAsync(household, sameKey.NameKey))
            .IsEqualTo(first.Id);
        await Assert
            .That(await cookbooks.FindIdByNameKeyAsync(other, sameKey.NameKey))
            .IsEqualTo(elsewhere.Id);
        await Assert.That(await cookbooks.FindIdByNameKeyAsync(household, "mondays")).IsNull();
    }

    [Test]
    public async Task Changing_the_places_of_a_cookbook_or_recipe_the_household_lacks_changes_nothing()
    {
        await using var host = new ContractHost(System);
        var cookbooks = await host.GetAsync<ICookbookRepository>();
        var household = await host.NewHouseholdAsync();
        var other = await host.NewHouseholdAsync();
        var (a, b) = (await RecipeAsync(host, household), await RecipeAsync(host, household));
        var theirs = await RecipeAsync(host, other);
        var book = Book("Weeknights", null, a, b);
        await cookbooks.AddAsync(household, book);
        var later = Created.AddMinutes(1);

        await cookbooks.AddRecipeAsync(household, book.Id, Guid.NewGuid(), later);
        await cookbooks.AddRecipeAsync(household, book.Id, theirs, later);
        await cookbooks.AddRecipeAsync(household, Guid.NewGuid(), a, later);
        await cookbooks.AddRecipeAsync(other, book.Id, theirs, later);
        await cookbooks.RemoveRecipeAsync(household, Guid.NewGuid(), a, later);
        await cookbooks.RemoveRecipeAsync(other, book.Id, a, later);
        await cookbooks.SetOrderAsync(household, Guid.NewGuid(), [b, a], later);
        await cookbooks.SetOrderAsync(other, book.Id, [b, a], later);

        var read = await cookbooks.FindAsync(household, book.Id);
        await Assert.That(read!.RecipeIds).IsEquivalentTo([a, b], CollectionOrdering.Matching);
        await Assert.That(read.UpdatedAt).IsEqualTo(Created);
        await Assert.That(await cookbooks.ListForRecipeAsync(other, theirs)).IsEmpty();
        await Assert.That(await cookbooks.ListAsync(other)).IsEmpty();
    }

    [Test]
    public async Task Updating_details_changes_only_the_name_description_and_updated_time_and_a_missing_cookbook_says_so()
    {
        await using var host = new ContractHost(System);
        var cookbooks = await host.GetAsync<ICookbookRepository>();
        var household = await host.NewHouseholdAsync();
        var soup = await RecipeAsync(host, household);
        var book = Book("Weeknights", "Old", soup);
        var missing = Book("Missing");
        await cookbooks.AddAsync(household, book);

        var updated = await cookbooks.UpdateDetailsAsync(
            household,
            book with
            {
                Name = "Midweek",
                Description = null,
                CreatedAt = Created.AddYears(-1),
                UpdatedAt = Created.AddHours(2),
                RecipeIds = [],
            }
        );
        var updatedMissing = await cookbooks.UpdateDetailsAsync(household, missing);
        var removedMissing = await cookbooks.RemoveAsync(household, missing.Id);

        await Assert.That(updated).IsTrue();
        await Assert.That(updatedMissing).IsFalse();
        await Assert.That(removedMissing).IsFalse();
        var read = await cookbooks.FindAsync(household, book.Id);
        await Assert.That(read!.Name).IsEqualTo("Midweek");
        await Assert.That(read.Description).IsNull();
        await Assert.That(read.UpdatedAt).IsEqualTo(Created.AddHours(2));
        await Assert.That(read.CreatedAt).IsEqualTo(Created);
        await Assert.That(read.RecipeIds).IsEquivalentTo([soup]);
        await Assert
            .That((await cookbooks.ListAsync(household)).Select(c => c.Name))
            .IsEquivalentTo(["Midweek"]);
    }

    private static async Task<Guid> RecipeAsync(ContractHost host, Guid household)
    {
        var recipe = Guid.NewGuid();
        await (await host.GetAsync<IRecipeRepository>()).AddAsync(
            household,
            ContractRecipes.Soup(recipe),
            host.AccountOf(household)
        );
        return recipe;
    }

    private static Cookbook Book(string name, string? description = null, params Guid[] recipes) =>
        new(Guid.NewGuid(), name, description, Created, Created, recipes);
}
