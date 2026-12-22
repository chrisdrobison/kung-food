using KungFood.Domain.Cookbooks;
using KungFood.Integration.Tests.HouseholdsApart;
using KungFood.Repositories;
using KungFood.Testing;
using Microsoft.Extensions.DependencyInjection;
using TUnit.Assertions.Enums;

namespace KungFood.Integration.Tests.Cookbooks;

/// <summary>What the Postgres cookbook adapter enforces when a caller has not checked first.</summary>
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
        var household = await host.CreateHouseholdAsync();
        var (stew, soup, bread) = (
            await AddRecipeAsync(host, household),
            await AddRecipeAsync(host, household),
            await AddRecipeAsync(host, household)
        );
        var book = CreateCookbook("Weeknights", "", stew, soup, bread) with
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
        var household = await host.CreateHouseholdAsync();
        var other = await host.CreateHouseholdAsync();
        var soup = await AddRecipeAsync(host, household);
        var first = CreateCookbook("Café Nights");
        var sundays = CreateCookbook("Sundays");
        var sameKey = CreateCookbook("cafe  nights", null, soup);
        var elsewhere = CreateCookbook("cafe  nights");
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
        var household = await host.CreateHouseholdAsync();
        var other = await host.CreateHouseholdAsync();
        var (a, b) = (await AddRecipeAsync(host, household), await AddRecipeAsync(host, household));
        var theirs = await AddRecipeAsync(host, other);
        var book = CreateCookbook("Weeknights", null, a, b);
        await cookbooks.AddAsync(household, book);
        var later = Created.AddMinutes(1);

        await cookbooks.AddRecipeAsync(household, book.Id, Guid.NewGuid(), later);
        await cookbooks.AddRecipeAsync(household, book.Id, theirs, later);
        await cookbooks.AddRecipeAsync(household, Guid.NewGuid(), a, later);
        await cookbooks.AddRecipeAsync(other, book.Id, theirs, later);
        await cookbooks.RemoveRecipeAsync(household, Guid.NewGuid(), a, later);
        await cookbooks.RemoveRecipeAsync(other, book.Id, a, later);
        await cookbooks.SetOrderAsync(household, Guid.NewGuid(), [b, a], [], later);
        await cookbooks.SetOrderAsync(other, book.Id, [b, a], [], later);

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
        var household = await host.CreateHouseholdAsync();
        var soup = await AddRecipeAsync(host, household);
        var book = CreateCookbook("Weeknights", "Old", soup);
        var missing = CreateCookbook("Missing");
        await cookbooks.AddAsync(household, book);

        var updated = await cookbooks.UpdateDetailsAsync(
            household,
            book with
            {
                Name = "Midweek",
                Description = null,
                CreatedAt = Created.AddYears(-1),
                UpdatedAt = Created.AddHours(2),
                UnsectionedRecipeIds = [],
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

    private static async Task<Guid> AddRecipeAsync(ContractHost host, Guid household)
    {
        var recipe = Guid.NewGuid();
        await (await host.GetAsync<IRecipeRepository>()).AddAsync(
            household,
            ContractRecipes.CreateSoup(recipe),
            host.GetAccountId(household)
        );
        return recipe;
    }

    [Test]
    public async Task A_cookbook_added_with_sections_keeps_them_and_their_recipes_in_the_order_given()
    {
        await using var host = new ContractHost(System);
        var cookbooks = await host.GetAsync<ICookbookRepository>();
        var household = await host.CreateHouseholdAsync();
        var (a, b, c) = (
            await AddRecipeAsync(host, household),
            await AddRecipeAsync(host, household),
            await AddRecipeAsync(host, household)
        );
        var book = CreateCookbook("Weeknights") with
        {
            UnsectionedRecipeIds = [b],
            Sections = [new(Guid.NewGuid(), "Soups", [c, a]), new(Guid.NewGuid(), "Bakes", [])],
        };

        var added = await cookbooks.AddAsync(household, book);

        await Assert.That(added).IsTrue();
        var read = await cookbooks.FindAsync(household, book.Id);
        await Assert.That(read!.UnsectionedRecipeIds).IsEquivalentTo([b]);
        await Assert
            .That(read.Sections.Select(s => s.Name))
            .IsEquivalentTo(["Soups", "Bakes"], CollectionOrdering.Matching);
        await Assert
            .That(read.Sections[0].RecipeIds)
            .IsEquivalentTo([c, a], CollectionOrdering.Matching);
        await Assert.That(read.Sections[1].RecipeIds).IsEmpty();
        await Assert.That(read.RecipeIds).IsEquivalentTo([b, c, a], CollectionOrdering.Matching);
    }

    [Test]
    public async Task The_section_name_index_limit_and_missing_ids_are_held_to_when_the_handlers_have_not_checked()
    {
        await using var host = new ContractHost(System);
        var cookbooks = await host.GetAsync<ICookbookRepository>();
        var household = await host.CreateHouseholdAsync();
        var book = CreateCookbook("Weeknights");
        await cookbooks.AddAsync(household, book);
        var soups = new CookbookSection(Guid.NewGuid(), "Soups", []);
        var bakes = new CookbookSection(Guid.NewGuid(), "Bakes", []);
        await cookbooks.AddSectionAsync(household, book.Id, soups, 2, Created);
        await cookbooks.AddSectionAsync(household, book.Id, bakes, 2, Created);

        var same = await cookbooks.AddSectionAsync(
            household,
            book.Id,
            new(Guid.NewGuid(), " SOUPS", []),
            3,
            Created
        );
        var full = await cookbooks.AddSectionAsync(
            household,
            book.Id,
            new(Guid.NewGuid(), "Sides", []),
            2,
            Created
        );
        var renamedToTaken = await cookbooks.RenameSectionAsync(
            household,
            book.Id,
            bakes.Id,
            "soups",
            Created
        );
        var renamedMissing = await cookbooks.RenameSectionAsync(
            household,
            book.Id,
            Guid.NewGuid(),
            "Sides",
            Created
        );
        var addedMissing = await cookbooks.AddSectionAsync(
            household,
            Guid.NewGuid(),
            new(Guid.NewGuid(), "Sides", []),
            2,
            Created
        );
        var removedMissing = await cookbooks.RemoveSectionAsync(
            household,
            book.Id,
            Guid.NewGuid(),
            Created
        );

        await Assert.That(same).IsEqualTo(CookbookSectionChangeResult.NameTaken);
        await Assert.That(full).IsEqualTo(CookbookSectionChangeResult.Full);
        await Assert.That(renamedToTaken).IsEqualTo(CookbookSectionChangeResult.NameTaken);
        await Assert.That(renamedMissing).IsEqualTo(CookbookSectionChangeResult.Missing);
        await Assert.That(addedMissing).IsEqualTo(CookbookSectionChangeResult.Missing);
        await Assert.That(removedMissing).IsFalse();
        var read = await cookbooks.FindAsync(household, book.Id);
        await Assert
            .That(read!.Sections.Select(s => s.Name))
            .IsEquivalentTo(["Soups", "Bakes"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task An_order_that_a_concurrent_change_has_made_stale_puts_what_it_left_out_last_where_it_was_and_ignores_what_is_gone()
    {
        await using var host = new ContractHost(System);
        var cookbooks = await host.GetAsync<ICookbookRepository>();
        var household = await host.CreateHouseholdAsync();
        var (a, b, c, d) = (
            await AddRecipeAsync(host, household),
            await AddRecipeAsync(host, household),
            await AddRecipeAsync(host, household),
            await AddRecipeAsync(host, household)
        );
        var (soups, bakes, sides) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var book = CreateCookbook("Weeknights") with
        {
            UnsectionedRecipeIds = [a],
            Sections =
            [
                new(soups, "Soups", [b, c]),
                new(bakes, "Bakes", [d]),
                new(sides, "Sides", []),
            ],
        };
        await cookbooks.AddAsync(household, book);

        // Leaves out c (in Soups) and Bakes and Sides, and names a recipe and a section that are not there.
        await cookbooks.SetOrderAsync(
            household,
            book.Id,
            [Guid.NewGuid(), d],
            [new(soups, [a, b]), new(Guid.NewGuid(), [c])],
            Created.AddMinutes(1)
        );

        var read = await cookbooks.FindAsync(household, book.Id);
        await Assert.That(read!.UnsectionedRecipeIds).IsEquivalentTo([d]);
        await Assert
            .That(read.Sections.Select(s => s.Name))
            .IsEquivalentTo(["Soups", "Bakes", "Sides"], CollectionOrdering.Matching);
        await Assert
            .That(read.Sections[0].RecipeIds)
            .IsEquivalentTo([a, b, c], CollectionOrdering.Matching);
        await Assert.That(read.Sections[1].RecipeIds).IsEmpty();
        await Assert.That(read.UpdatedAt).IsEqualTo(Created.AddMinutes(1));
    }

    [Test]
    public async Task Suggested_sections_a_change_has_made_stale_are_refused_whole_by_the_adapter_when_the_handlers_have_not_checked()
    {
        await using var host = new ContractHost(System);
        var cookbooks = await host.GetAsync<ICookbookRepository>();
        var household = await host.CreateHouseholdAsync();
        var (a, b, c) = (
            await AddRecipeAsync(host, household),
            await AddRecipeAsync(host, household),
            await AddRecipeAsync(host, household)
        );
        var soups = Guid.NewGuid();
        var book = CreateCookbook("Weeknights") with
        {
            UnsectionedRecipeIds = [a, b],
            Sections = [new(soups, "Soups", [c])],
        };
        await cookbooks.AddAsync(household, book);
        CookbookSection CreateSection(string name, params Guid[] recipes) =>
            new(Guid.NewGuid(), name, recipes);

        var sectioned = await cookbooks.AddSuggestedSectionsAsync(
            household,
            book.Id,
            [],
            [CreateSection("Pies", a, c)],
            50,
            Created
        );
        var unknown = await cookbooks.AddSuggestedSectionsAsync(
            household,
            book.Id,
            [],
            [CreateSection("Pies", a, Guid.NewGuid())],
            50,
            Created
        );
        var twice = await cookbooks.AddSuggestedSectionsAsync(
            household,
            book.Id,
            [new(soups, [a])],
            [CreateSection("Pies", a)],
            50,
            Created
        );
        var sectionGone = await cookbooks.AddSuggestedSectionsAsync(
            household,
            book.Id,
            [new(Guid.NewGuid(), [a])],
            [],
            50,
            Created
        );
        var taken = await cookbooks.AddSuggestedSectionsAsync(
            household,
            book.Id,
            [],
            [CreateSection(" SOUPS", a)],
            50,
            Created
        );
        var full = await cookbooks.AddSuggestedSectionsAsync(
            household,
            book.Id,
            [],
            [CreateSection("Pies", a)],
            1,
            Created
        );
        var missing = await cookbooks.AddSuggestedSectionsAsync(
            household,
            Guid.NewGuid(),
            [],
            [CreateSection("Pies", a)],
            50,
            Created
        );

        await Assert.That(sectioned).IsEqualTo(CookbookSectionChangeResult.Mismatch);
        await Assert.That(unknown).IsEqualTo(CookbookSectionChangeResult.Mismatch);
        await Assert.That(twice).IsEqualTo(CookbookSectionChangeResult.Mismatch);
        await Assert.That(sectionGone).IsEqualTo(CookbookSectionChangeResult.Mismatch);
        await Assert.That(taken).IsEqualTo(CookbookSectionChangeResult.NameTaken);
        await Assert.That(full).IsEqualTo(CookbookSectionChangeResult.Full);
        await Assert.That(missing).IsEqualTo(CookbookSectionChangeResult.Missing);
        var read = await cookbooks.FindAsync(household, book.Id);
        await Assert.That(read!.DescribeLayout()).IsEqualTo(book.DescribeLayout());
    }

    private static Cookbook CreateCookbook(
        string name,
        string? description = null,
        params Guid[] recipes
    ) => new(Guid.NewGuid(), name, description, Created, Created, recipes);
}
