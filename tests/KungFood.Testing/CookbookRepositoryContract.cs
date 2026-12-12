using KungFood.Domain.Cookbooks;
using KungFood.Repositories;
using TUnit.Assertions.Enums;

namespace KungFood.Testing;

/// <summary>What every <see cref="ICookbookRepository"/> does. The in-memory fake and the Postgres adapter both inherit it.</summary>
public abstract class CookbookRepositoryContract
{
    private static readonly DateTimeOffset Created = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid LowestId = new("00000000-0000-0000-0000-000000000001");
    private static readonly Guid HighestId = new("ffffffff-ffff-ffff-ffff-ffffffffffff");

    protected abstract Task<ICookbookRepository> CreateRepositoryAsync();

    /// <summary>A household the repository can keep cookbooks for.</summary>
    protected abstract Task<Guid> NewHouseholdAsync();

    /// <summary>Makes a recipe with this id in the household.</summary>
    protected abstract Task AddRecipeAsync(Guid householdId, Guid recipeId);

    /// <summary>Removes the household's recipe, as deleting it does.</summary>
    protected abstract Task RemoveRecipeAsync(Guid householdId, Guid recipeId);

    [Test]
    public async Task A_household_with_no_cookbooks_lists_and_finds_none()
    {
        var repository = await CreateRepositoryAsync();
        var household = await NewHouseholdAsync();

        await Assert.That(await repository.ListAsync(household)).IsEmpty();
        await Assert.That(await repository.FindAsync(household, Guid.NewGuid())).IsNull();
        await Assert.That(await repository.FindIdByNameKeyAsync(household, "weeknights")).IsNull();
        await Assert.That(await repository.ListForRecipeAsync(household, Guid.NewGuid())).IsEmpty();
    }

    [Test]
    public async Task A_cookbook_is_read_back_with_its_details_and_its_recipes_in_the_order_given()
    {
        var repository = await CreateRepositoryAsync();
        var household = await NewHouseholdAsync();
        var (stew, soup, bread) = (
            await RecipeAsync(household),
            await RecipeAsync(household),
            await RecipeAsync(household)
        );
        var book = Book("Weeknights", "Quick suppers", stew, soup, bread) with
        {
            UpdatedAt = Created.AddMinutes(5),
        };

        var added = await repository.AddAsync(household, book);

        await Assert.That(added).IsTrue();
        var read = await repository.FindAsync(household, book.Id);
        await Assert.That(read!.Id).IsEqualTo(book.Id);
        await Assert.That(read.Name).IsEqualTo("Weeknights");
        await Assert.That(read.Description).IsEqualTo("Quick suppers");
        await Assert.That(read.CreatedAt).IsEqualTo(Created);
        await Assert.That(read.UpdatedAt).IsEqualTo(Created.AddMinutes(5));
        await Assert
            .That(read.RecipeIds)
            .IsEquivalentTo([stew, soup, bread], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Names_and_descriptions_come_back_as_given_including_non_ascii_empty_and_the_longest()
    {
        var repository = await CreateRepositoryAsync();
        var household = await NewHouseholdAsync();
        var longest = Book(
            new string('é', CookbookRules.NameMaxLength),
            new string('日', CookbookRules.DescriptionMaxLength)
        );
        var accented = Book("Crème brûlée 日本語", "");
        var plain = Book("Plain", null);
        foreach (var book in new[] { longest, accented, plain })
            await repository.AddAsync(household, book);

        var readLongest = await repository.FindAsync(household, longest.Id);
        var readAccented = await repository.FindAsync(household, accented.Id);
        var readPlain = await repository.FindAsync(household, plain.Id);

        await Assert.That(readLongest!.Name).IsEqualTo(longest.Name);
        await Assert.That(readLongest.Description).IsEqualTo(longest.Description);
        await Assert.That(readAccented!.Name).IsEqualTo("Crème brûlée 日本語");
        await Assert.That(readAccented.Description).IsEqualTo("");
        await Assert.That(readPlain!.Description).IsNull();
    }

    [Test]
    public async Task Cookbooks_are_listed_by_name_without_regard_to_case_each_with_its_recipe_count()
    {
        var repository = await CreateRepositoryAsync();
        var household = await NewHouseholdAsync();
        var (stew, soup) = (await RecipeAsync(household), await RecipeAsync(household));
        await repository.AddAsync(household, Book("banana", "Fruit"));
        await repository.AddAsync(household, Book("Apple", null, stew, soup));
        await repository.AddAsync(household, Book("Cherry"));
        await repository.AddAsync(household, Book("apricot", null, soup));

        var listed = await repository.ListAsync(household);

        await Assert
            .That(listed.Select(c => c.Name))
            .IsEquivalentTo(["Apple", "apricot", "banana", "Cherry"], CollectionOrdering.Matching);
        await Assert
            .That(listed.Select(c => c.RecipeCount))
            .IsEquivalentTo([2, 1, 0, 0], CollectionOrdering.Matching);
        await Assert.That(listed.Single(c => c.Name == "banana").Description).IsEqualTo("Fruit");
        await Assert.That(listed.Single(c => c.Name == "Cherry").Description).IsNull();
    }

    [Test]
    public async Task A_name_key_belongs_to_one_cookbook_of_a_household_and_a_second_with_it_is_refused_whole()
    {
        var repository = await CreateRepositoryAsync();
        var household = await NewHouseholdAsync();
        var other = await NewHouseholdAsync();
        var soup = await RecipeAsync(household);
        var first = Book("Café Nights");
        var sameKey = Book("cafe  nights", null, soup);
        await repository.AddAsync(household, first);

        var added = await repository.AddAsync(household, sameKey);
        var addedElsewhere = await repository.AddAsync(other, sameKey);

        await Assert.That(added).IsFalse();
        await Assert.That(addedElsewhere).IsTrue();
        await Assert.That(await repository.FindAsync(household, sameKey.Id)).IsNull();
        await Assert.That(await repository.ListForRecipeAsync(household, soup)).IsEmpty();
        await Assert
            .That((await repository.ListAsync(household)).Select(c => c.Name))
            .IsEquivalentTo(["Café Nights"]);
        await Assert
            .That(await repository.FindIdByNameKeyAsync(household, first.NameKey))
            .IsEqualTo(first.Id);
        await Assert
            .That(await repository.FindIdByNameKeyAsync(household, sameKey.NameKey))
            .IsEqualTo(first.Id);
        await Assert
            .That(await repository.FindIdByNameKeyAsync(other, sameKey.NameKey))
            .IsEqualTo(sameKey.Id);
        await Assert.That(await repository.FindIdByNameKeyAsync(household, "sundays")).IsNull();
    }

    [Test]
    public async Task Renaming_to_a_name_key_another_cookbook_has_is_refused_and_to_the_cookbooks_own_is_allowed()
    {
        var repository = await CreateRepositoryAsync();
        var household = await NewHouseholdAsync();
        var first = Book("Café Nights");
        var other = Book("Sundays");
        await repository.AddAsync(household, first);
        await repository.AddAsync(household, other);

        var taken = await repository.UpdateDetailsAsync(
            household,
            other with
            {
                Name = "CAFE nights",
            }
        );
        var own = await repository.UpdateDetailsAsync(
            household,
            first with
            {
                Name = "CAFÉ NIGHTS",
            }
        );

        await Assert.That(taken).IsFalse();
        await Assert.That(own).IsTrue();
        await Assert
            .That((await repository.FindAsync(household, other.Id))!.Name)
            .IsEqualTo("Sundays");
        await Assert
            .That((await repository.FindAsync(household, first.Id))!.Name)
            .IsEqualTo("CAFÉ NIGHTS");
    }

    [Test]
    public async Task Renaming_frees_the_old_name_key_and_removing_frees_it_too()
    {
        var repository = await CreateRepositoryAsync();
        var household = await NewHouseholdAsync();
        var first = Book("Weeknights");
        var second = Book("Sundays");
        await repository.AddAsync(household, first);
        await repository.AddAsync(household, second);

        await repository.UpdateDetailsAsync(household, first with { Name = "Late suppers" });
        var reused = await repository.AddAsync(household, Book("Weeknights"));
        var removed = await repository.RemoveAsync(household, second.Id);
        var reusedAfterRemoval = await repository.AddAsync(household, Book("Sundays"));

        await Assert.That(reused).IsTrue();
        await Assert.That(removed).IsTrue();
        await Assert.That(reusedAfterRemoval).IsTrue();
        await Assert
            .That(await repository.FindIdByNameKeyAsync(household, "late suppers"))
            .IsEqualTo(first.Id);
    }

    [Test]
    public async Task Updating_details_replaces_the_name_description_and_updated_time_and_leaves_the_rest()
    {
        var repository = await CreateRepositoryAsync();
        var household = await NewHouseholdAsync();
        var soup = await RecipeAsync(household);
        var book = Book("Weeknights", "Old", soup);
        await repository.AddAsync(household, book);

        var updated = await repository.UpdateDetailsAsync(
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

        await Assert.That(updated).IsTrue();
        var read = await repository.FindAsync(household, book.Id);
        await Assert.That(read!.Name).IsEqualTo("Midweek");
        await Assert.That(read.Description).IsNull();
        await Assert.That(read.UpdatedAt).IsEqualTo(Created.AddHours(2));
        await Assert.That(read.CreatedAt).IsEqualTo(Created);
        await Assert.That(read.RecipeIds).IsEquivalentTo([soup]);
        await Assert.That(await repository.FindIdByNameKeyAsync(household, "weeknights")).IsNull();
        await Assert
            .That(await repository.FindIdByNameKeyAsync(household, "midweek"))
            .IsEqualTo(book.Id);
    }

    [Test]
    public async Task Updating_or_removing_a_cookbook_that_is_not_there_says_so_and_makes_nothing()
    {
        var repository = await CreateRepositoryAsync();
        var household = await NewHouseholdAsync();
        var missing = Book("Missing");

        var updated = await repository.UpdateDetailsAsync(household, missing);
        var removed = await repository.RemoveAsync(household, missing.Id);

        await Assert.That(updated).IsFalse();
        await Assert.That(removed).IsFalse();
        await Assert.That(await repository.ListAsync(household)).IsEmpty();
    }

    [Test]
    public async Task Removing_a_cookbook_keeps_its_recipes_and_the_other_cookbooks()
    {
        var repository = await CreateRepositoryAsync();
        var household = await NewHouseholdAsync();
        var (stew, soup) = (await RecipeAsync(household), await RecipeAsync(household));
        var weeknights = Book("Weeknights", null, stew, soup);
        var sundays = Book("Sundays", null, soup);
        await repository.AddAsync(household, weeknights);
        await repository.AddAsync(household, sundays);

        var removed = await repository.RemoveAsync(household, weeknights.Id);
        var again = await repository.RemoveAsync(household, weeknights.Id);
        await repository.AddRecipeAsync(household, sundays.Id, stew, Created.AddMinutes(1));

        await Assert.That(removed).IsTrue();
        await Assert.That(again).IsFalse();
        await Assert.That(await repository.FindAsync(household, weeknights.Id)).IsNull();
        await Assert
            .That((await repository.FindAsync(household, sundays.Id))!.RecipeIds)
            .IsEquivalentTo([soup, stew], CollectionOrdering.Matching);
        await Assert
            .That((await repository.ListForRecipeAsync(household, stew)).Count)
            .IsEqualTo(1);
    }

    [Test]
    public async Task A_recipe_is_put_at_the_end_once_and_only_a_real_addition_changes_the_updated_time()
    {
        var repository = await CreateRepositoryAsync();
        var household = await NewHouseholdAsync();
        var (first, second, third) = (
            await RecipeAsync(household),
            await RecipeAsync(household),
            await RecipeAsync(household)
        );
        var book = Book("Weeknights");
        await repository.AddAsync(household, book);

        await repository.AddRecipeAsync(household, book.Id, second, Created.AddMinutes(1));
        await repository.AddRecipeAsync(household, book.Id, first, Created.AddMinutes(2));
        await repository.AddRecipeAsync(household, book.Id, third, Created.AddMinutes(3));
        await repository.AddRecipeAsync(household, book.Id, first, Created.AddMinutes(4));

        var read = await repository.FindAsync(household, book.Id);
        await Assert
            .That(read!.RecipeIds)
            .IsEquivalentTo([second, first, third], CollectionOrdering.Matching);
        await Assert.That(read.UpdatedAt).IsEqualTo(Created.AddMinutes(3));
    }

    [Test]
    public async Task Adding_a_recipe_the_household_lacks_or_to_a_cookbook_it_lacks_changes_nothing()
    {
        var repository = await CreateRepositoryAsync();
        var household = await NewHouseholdAsync();
        var other = await NewHouseholdAsync();
        var soup = await RecipeAsync(household);
        var theirs = await RecipeAsync(other);
        var book = Book("Weeknights");
        await repository.AddAsync(household, book);

        await repository.AddRecipeAsync(household, book.Id, Guid.NewGuid(), Created.AddMinutes(1));
        await repository.AddRecipeAsync(household, book.Id, theirs, Created.AddMinutes(1));
        await repository.AddRecipeAsync(household, Guid.NewGuid(), soup, Created.AddMinutes(1));
        await repository.AddRecipeAsync(other, book.Id, theirs, Created.AddMinutes(1));

        var read = await repository.FindAsync(household, book.Id);
        await Assert.That(read!.RecipeIds).IsEmpty();
        await Assert.That(read.UpdatedAt).IsEqualTo(Created);
        await Assert.That(await repository.ListForRecipeAsync(other, theirs)).IsEmpty();
        await Assert.That(await repository.ListAsync(other)).IsEmpty();
    }

    [Test]
    public async Task Taking_a_recipe_out_closes_the_gap_and_a_recipe_added_next_goes_after_the_rest()
    {
        var repository = await CreateRepositoryAsync();
        var household = await NewHouseholdAsync();
        var (a, b, c, d) = (
            await RecipeAsync(household),
            await RecipeAsync(household),
            await RecipeAsync(household),
            await RecipeAsync(household)
        );
        var book = Book("Weeknights", null, a, b, c);
        await repository.AddAsync(household, book);

        await repository.RemoveRecipeAsync(household, book.Id, b, Created.AddMinutes(1));
        await repository.AddRecipeAsync(household, book.Id, d, Created.AddMinutes(2));

        var read = await repository.FindAsync(household, book.Id);
        await Assert.That(read!.RecipeIds).IsEquivalentTo([a, c, d], CollectionOrdering.Matching);
        await Assert.That(read.UpdatedAt).IsEqualTo(Created.AddMinutes(2));
        await Assert.That(await repository.ListForRecipeAsync(household, b)).IsEmpty();
    }

    [Test]
    public async Task Taking_out_a_recipe_that_is_not_there_or_from_a_cookbook_that_is_not_there_changes_nothing()
    {
        var repository = await CreateRepositoryAsync();
        var household = await NewHouseholdAsync();
        var (a, b) = (await RecipeAsync(household), await RecipeAsync(household));
        var book = Book("Weeknights", null, a);
        await repository.AddAsync(household, book);

        await repository.RemoveRecipeAsync(household, book.Id, b, Created.AddMinutes(1));
        await repository.RemoveRecipeAsync(household, Guid.NewGuid(), a, Created.AddMinutes(1));

        var read = await repository.FindAsync(household, book.Id);
        await Assert.That(read!.RecipeIds).IsEquivalentTo([a]);
        await Assert.That(read.UpdatedAt).IsEqualTo(Created);
    }

    [Test]
    public async Task A_new_order_is_kept_and_stamps_the_updated_time()
    {
        var repository = await CreateRepositoryAsync();
        var household = await NewHouseholdAsync();
        var (a, b, c) = (
            await RecipeAsync(household),
            await RecipeAsync(household),
            await RecipeAsync(household)
        );
        var book = Book("Weeknights", null, a, b, c);
        await repository.AddAsync(household, book);

        await repository.SetOrderAsync(household, book.Id, [c, a, b], Created.AddMinutes(1));
        await repository.SetOrderAsync(household, Guid.NewGuid(), [b, c, a], Created.AddMinutes(2));

        var read = await repository.FindAsync(household, book.Id);
        await Assert.That(read!.RecipeIds).IsEquivalentTo([c, a, b], CollectionOrdering.Matching);
        await Assert.That(read.UpdatedAt).IsEqualTo(Created.AddMinutes(1));
    }

    [Test]
    public async Task The_cookbooks_holding_a_recipe_are_listed_by_name()
    {
        var repository = await CreateRepositoryAsync();
        var household = await NewHouseholdAsync();
        var (a, b) = (await RecipeAsync(household), await RecipeAsync(household));
        var zeta = Book("zeta", null, a);
        var alpha = Book("Alpha", null, a, b);
        var mid = Book("Mid", null, b);
        foreach (var book in new[] { zeta, alpha, mid })
            await repository.AddAsync(household, book);

        var holdingA = await repository.ListForRecipeAsync(household, a);
        var holdingB = await repository.ListForRecipeAsync(household, b);

        await Assert
            .That(holdingA.Select(c => (c.Id, c.Name)))
            .IsEquivalentTo([(alpha.Id, "Alpha"), (zeta.Id, "zeta")], CollectionOrdering.Matching);
        await Assert
            .That(holdingB.Select(c => c.Id))
            .IsEquivalentTo([alpha.Id, mid.Id], CollectionOrdering.Matching);
        await Assert.That(await repository.ListForRecipeAsync(household, Guid.NewGuid())).IsEmpty();
    }

    [Test]
    public async Task Another_household_sees_none_of_it_and_cannot_change_it()
    {
        var repository = await CreateRepositoryAsync();
        var household = await NewHouseholdAsync();
        var other = await NewHouseholdAsync();
        var (soup, theirs) = (await RecipeAsync(household), await RecipeAsync(other));
        var book = Book("Weeknights", "Quick", soup);
        await repository.AddAsync(household, book);

        var removed = await repository.RemoveAsync(other, book.Id);
        var renamed = await repository.UpdateDetailsAsync(other, book with { Name = "Stolen" });
        await repository.RemoveRecipeAsync(other, book.Id, soup, Created.AddMinutes(1));
        await repository.SetOrderAsync(other, book.Id, [theirs], Created.AddMinutes(1));

        await Assert.That(await repository.FindAsync(other, book.Id)).IsNull();
        await Assert.That(await repository.ListAsync(other)).IsEmpty();
        await Assert.That(await repository.FindIdByNameKeyAsync(other, book.NameKey)).IsNull();
        await Assert.That(await repository.ListForRecipeAsync(other, soup)).IsEmpty();
        await Assert.That(removed).IsFalse();
        await Assert.That(renamed).IsFalse();
        var kept = await repository.FindAsync(household, book.Id);
        await Assert.That(kept!.Name).IsEqualTo("Weeknights");
        await Assert.That(kept.RecipeIds).IsEquivalentTo([soup]);
        await Assert.That(kept.UpdatedAt).IsEqualTo(Created);
    }

    [Test]
    public async Task Removing_a_recipe_from_the_household_takes_it_out_of_every_cookbook_and_leaves_the_order_of_the_rest()
    {
        var repository = await CreateRepositoryAsync();
        var household = await NewHouseholdAsync();
        var (a, gone, b, c) = (
            await RecipeAsync(household),
            await RecipeAsync(household),
            await RecipeAsync(household),
            await RecipeAsync(household)
        );
        var weeknights = Book("Weeknights", null, a, gone, b);
        var sundays = Book("Sundays", null, gone, c);
        await repository.AddAsync(household, weeknights);
        await repository.AddAsync(household, sundays);

        await RemoveRecipeAsync(household, gone);

        await Assert
            .That((await repository.FindAsync(household, weeknights.Id))!.RecipeIds)
            .IsEquivalentTo([a, b], CollectionOrdering.Matching);
        await Assert
            .That((await repository.FindAsync(household, sundays.Id))!.RecipeIds)
            .IsEquivalentTo([c]);
        await Assert
            .That((await repository.ListAsync(household)).Select(l => (l.Name, l.RecipeCount)))
            .IsEquivalentTo([("Sundays", 1), ("Weeknights", 2)], CollectionOrdering.Matching);
        await Assert.That(await repository.ListForRecipeAsync(household, gone)).IsEmpty();
    }

    // Postgres numbers a new place by the count of places, so a gap left by the removal makes it tie with the last one.
    [Test]
    public async Task A_recipe_added_after_another_was_removed_from_the_household_still_goes_to_the_end()
    {
        var repository = await CreateRepositoryAsync();
        var household = await NewHouseholdAsync();
        var (first, gone) = (await RecipeAsync(household), await RecipeAsync(household));
        var last = await RecipeAsync(household, HighestId);
        var next = await RecipeAsync(household, LowestId);
        var book = Book("Weeknights", null, first, gone, last);
        await repository.AddAsync(household, book);
        await RemoveRecipeAsync(household, gone);

        await repository.AddRecipeAsync(household, book.Id, next, Created.AddMinutes(1));

        await Assert
            .That((await repository.FindAsync(household, book.Id))!.RecipeIds)
            .IsEquivalentTo([first, last, next], CollectionOrdering.Matching);
    }

    private async Task<Guid> RecipeAsync(Guid household, Guid? id = null)
    {
        var recipe = id ?? Guid.NewGuid();
        await AddRecipeAsync(household, recipe);
        return recipe;
    }

    private static Cookbook Book(string name, string? description = null, params Guid[] recipes) =>
        new(Guid.NewGuid(), name, description, Created, Created, recipes);
}
