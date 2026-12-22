using FluentResults;
using KungFood.Application.Cookbooks;
using KungFood.Application.Recipes;
using KungFood.Domain.Cookbooks;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.UseCases;
using TUnit.Assertions.Enums;

namespace KungFood.Integration.Tests.Cookbooks;

public class SectionsInACookbook
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 17, 12, 0, 0, TimeSpan.Zero);

    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task A_section_made_by_hand_is_the_last_one_and_empty_and_the_recipes_stay_in_no_section()
    {
        var sam = await App.CreateHouseholdAsync();
        App.Clock.Set(Noon);
        var cookbook = await App.MakeCookbook(sam, "Weeknights");
        var (a, b, c) = (
            await App.MakeRecipe(sam, "Ants"),
            await App.MakeRecipe(sam, "Beans"),
            await App.MakeRecipe(sam, "Chili")
        );
        foreach (var recipe in new[] { a, b, c })
            await App.Add(sam, cookbook, recipe);
        await App.MakeSection(sam, cookbook, "Bakes");

        App.Clock.Set(Noon.AddMinutes(1));
        var soups = await App.Send<Result<CookbookSection>>(
            new AddCookbookSection(sam, cookbook.Id, "  Soups ")
        );

        await Assert.That(soups.IsSuccess).IsTrue();
        await Assert.That(soups.Value.Name).IsEqualTo("Soups");
        var stored = await App.GetStoredCookbookAsync(sam, cookbook);
        await Assert.That(stored.Sections.JoinSectionNames()).IsEqualTo("Bakes, Soups");
        await Assert.That(stored.Sections.Last().Id).IsEqualTo(soups.Value.Id);
        await Assert.That(stored.Sections.SelectMany(s => s.RecipeIds)).IsEmpty();
        await Assert
            .That(stored.UnsectionedRecipeIds)
            .IsEquivalentTo([a.Id, b.Id, c.Id], CollectionOrdering.Matching);
        await Assert.That(stored.UpdatedAt).IsEqualTo(Noon.AddMinutes(1));
    }

    [Test]
    public async Task A_recipe_moved_into_a_section_is_there_and_in_no_other_and_the_cookbook_holds_the_same_recipes()
    {
        var sam = await App.CreateHouseholdAsync();
        var cookbook = await App.MakeCookbook(sam, "Weeknights");
        var (a, b, c) = (
            await App.MakeRecipe(sam, "Ants"),
            await App.MakeRecipe(sam, "Beans"),
            await App.MakeRecipe(sam, "Chili")
        );
        foreach (var recipe in new[] { a, b, c })
            await App.Add(sam, cookbook, recipe);
        var soups = await App.MakeSection(sam, cookbook, "Soups");
        var bakes = await App.MakeSection(sam, cookbook, "Bakes");
        App.Clock.Set(Noon);

        var first = await App.SetCookbookOrderAsync(
            sam,
            cookbook,
            [a.Id, c.Id],
            (soups, [b.Id]),
            (bakes, [])
        );
        var moved = await App.SetCookbookOrderAsync(
            sam,
            cookbook,
            [a.Id],
            (soups, [b.Id]),
            (bakes, [c.Id])
        );
        var across = await App.SetCookbookOrderAsync(
            sam,
            cookbook,
            [],
            (bakes, [c.Id, b.Id]),
            (soups, [a.Id])
        );

        await Assert.That(first.IsSuccess && moved.IsSuccess && across.IsSuccess).IsTrue();
        var opened = await App.OpenCookbookAsync(sam, cookbook);
        var stored = opened.Cookbook;
        await Assert.That(stored.UnsectionedRecipeIds).IsEmpty();
        await Assert.That(stored.Sections.JoinSectionNames()).IsEqualTo("Bakes, Soups");
        await Assert
            .That(stored.Sections[0].RecipeIds)
            .IsEquivalentTo([c.Id, b.Id], CollectionOrdering.Matching);
        await Assert.That(stored.Sections[1].RecipeIds).IsEquivalentTo([a.Id]);
        await Assert
            .That(opened.Recipes.Select(r => r.Id))
            .IsEquivalentTo([c.Id, b.Id, a.Id], CollectionOrdering.Matching);
        await Assert.That(stored.UpdatedAt).IsEqualTo(Noon);
    }

    [Test]
    public async Task Removing_a_section_keeps_its_recipes_at_the_end_of_those_in_no_section_in_the_same_order()
    {
        var sam = await App.CreateHouseholdAsync();
        var cookbook = await App.MakeCookbook(sam, "Weeknights");
        var (a, b, c, d) = (
            await App.MakeRecipe(sam, "Ants"),
            await App.MakeRecipe(sam, "Beans"),
            await App.MakeRecipe(sam, "Chili"),
            await App.MakeRecipe(sam, "Dal")
        );
        foreach (var recipe in new[] { a, b, c, d })
            await App.Add(sam, cookbook, recipe);
        var soups = await App.MakeSection(sam, cookbook, "Soups");
        var bakes = await App.MakeSection(sam, cookbook, "Bakes");
        await App.SetCookbookOrderAsync(
            sam,
            cookbook,
            [a.Id],
            (soups, [d.Id, b.Id]),
            (bakes, [c.Id])
        );
        App.Clock.Set(Noon);

        var removed = await App.Send<Result>(new RemoveCookbookSection(sam, cookbook.Id, soups.Id));

        await Assert.That(removed.IsSuccess).IsTrue();
        var stored = await App.GetStoredCookbookAsync(sam, cookbook);
        await Assert
            .That(stored.UnsectionedRecipeIds)
            .IsEquivalentTo([a.Id, d.Id, b.Id], CollectionOrdering.Matching);
        await Assert.That(stored.Sections.JoinSectionNames()).IsEqualTo("Bakes");
        await Assert.That(stored.Sections[0].RecipeIds).IsEquivalentTo([c.Id]);
        await Assert
            .That(stored.RecipeIds)
            .IsEquivalentTo([a.Id, d.Id, b.Id, c.Id], CollectionOrdering.Matching);
        await Assert.That(stored.UpdatedAt).IsEqualTo(Noon);
    }

    [Test]
    public async Task A_recipe_added_to_a_cookbook_with_sections_is_the_last_of_those_in_no_section()
    {
        var sam = await App.CreateHouseholdAsync();
        var cookbook = await App.MakeCookbook(sam, "Weeknights");
        var (a, b, c) = (
            await App.MakeRecipe(sam, "Ants"),
            await App.MakeRecipe(sam, "Beans"),
            await App.MakeRecipe(sam, "Chili")
        );
        await App.Add(sam, cookbook, a);
        await App.Add(sam, cookbook, b);
        var soups = await App.MakeSection(sam, cookbook, "Soups");
        await App.SetCookbookOrderAsync(sam, cookbook, [a.Id], (soups, [b.Id]));

        await App.Add(sam, cookbook, c);

        var stored = await App.GetStoredCookbookAsync(sam, cookbook);
        await Assert
            .That(stored.UnsectionedRecipeIds)
            .IsEquivalentTo([a.Id, c.Id], CollectionOrdering.Matching);
        await Assert.That(stored.Sections[0].RecipeIds).IsEquivalentTo([b.Id]);
        await Assert
            .That((await App.OpenCookbookAsync(sam, cookbook)).Recipes.Select(r => r.Id))
            .IsEquivalentTo([a.Id, c.Id, b.Id], CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_section_name_another_section_has_in_other_case_or_accents_is_refused_whether_made_or_renamed()
    {
        var sam = await App.CreateHouseholdAsync();
        var cookbook = await App.MakeCookbook(sam, "Weeknights");
        var soups = await App.MakeSection(sam, cookbook, "Soups");
        var bakes = await App.MakeSection(sam, cookbook, "Crème");

        var made = await App.Send<Result<CookbookSection>>(
            new AddCookbookSection(sam, cookbook.Id, "soups")
        );
        var renamed = await App.Send<Result<CookbookSection>>(
            new RenameCookbookSection(sam, cookbook.Id, bakes.Id, "SOUPS")
        );
        var accents = await App.Send<Result<CookbookSection>>(
            new AddCookbookSection(sam, cookbook.Id, " creme ")
        );

        await Assert.That(made.HasError<CookbookSectionNameTaken>()).IsTrue();
        await Assert.That(renamed.HasError<CookbookSectionNameTaken>()).IsTrue();
        await Assert.That(accents.HasError<CookbookSectionNameTaken>()).IsTrue();
        await Assert
            .That((await App.GetStoredCookbookAsync(sam, cookbook)).Sections.JoinSectionNames())
            .IsEqualTo("Soups, Crème");
        await Assert.That(soups.Name).IsEqualTo("Soups");
    }

    [Test]
    public async Task A_section_may_be_renamed_to_its_own_name_in_other_case_and_another_cookbook_may_have_the_name()
    {
        var sam = await App.CreateHouseholdAsync();
        App.Clock.Set(Noon);
        var cookbook = await App.MakeCookbook(sam, "Weeknights");
        var other = await App.MakeCookbook(sam, "Sundays");
        var a = await App.MakeRecipe(sam, "Ants");
        await App.Add(sam, cookbook, a);
        var soups = await App.MakeSection(sam, cookbook, "Soups");
        await App.SetCookbookOrderAsync(sam, cookbook, [], (soups, [a.Id]));
        App.Clock.Set(Noon.AddMinutes(1));

        var renamed = await App.Send<Result<CookbookSection>>(
            new RenameCookbookSection(sam, cookbook.Id, soups.Id, "  SOUPS  ")
        );
        var elsewhere = await App.Send<Result<CookbookSection>>(
            new AddCookbookSection(sam, other.Id, "Soups")
        );

        await Assert.That(renamed.IsSuccess).IsTrue();
        await Assert.That(renamed.Value.Id).IsEqualTo(soups.Id);
        await Assert.That(renamed.Value.Name).IsEqualTo("SOUPS");
        await Assert.That(elsewhere.IsSuccess).IsTrue();
        var stored = await App.GetStoredCookbookAsync(sam, cookbook);
        await Assert.That(stored.Sections.JoinSectionNames()).IsEqualTo("SOUPS");
        await Assert.That(stored.Sections[0].RecipeIds).IsEquivalentTo([a.Id]);
        await Assert.That(stored.UpdatedAt).IsEqualTo(Noon.AddMinutes(1));
    }

    [Test]
    [Arguments("blank")]
    [Arguments("too-long")]
    public async Task A_blank_or_over_long_section_name_is_refused_whether_made_or_renamed(
        string reason
    )
    {
        var name =
            reason == "blank" ? "  \n " : $" {new string('s', CookbookRules.NameMaxLength + 1)} ";
        var sam = await App.CreateHouseholdAsync();
        var cookbook = await App.MakeCookbook(sam, "Weeknights");
        var soups = await App.MakeSection(sam, cookbook, "Soups");
        var expected = reason == "blank" ? CookbookNameProblem.Blank : CookbookNameProblem.TooLong;

        var made = await App.Send<Result<CookbookSection>>(
            new AddCookbookSection(sam, cookbook.Id, name)
        );
        var renamed = await App.Send<Result<CookbookSection>>(
            new RenameCookbookSection(sam, cookbook.Id, soups.Id, name)
        );

        foreach (var refused in new[] { made, renamed })
        {
            await Assert.That(refused.HasError<CookbookSectionNameInvalid>()).IsTrue();
            await Assert
                .That(refused.Errors.OfType<CookbookSectionNameInvalid>().Single().Problem)
                .IsEqualTo(expected);
        }
        await Assert
            .That((await App.GetStoredCookbookAsync(sam, cookbook)).Sections.JoinSectionNames())
            .IsEqualTo("Soups");
    }

    [Test]
    public async Task A_cookbook_has_at_most_fifty_sections()
    {
        var sam = await App.CreateHouseholdAsync();
        var cookbook = await App.MakeCookbook(sam, "Weeknights");
        for (var number = 1; number <= CookbookRules.MaxSections; number++)
            await App.MakeSection(sam, cookbook, $"Section {number}");

        var fiftyFirst = await App.Send<Result<CookbookSection>>(
            new AddCookbookSection(sam, cookbook.Id, "One more")
        );

        await Assert.That(fiftyFirst.HasError<CookbookSectionsFull>()).IsTrue();
        await Assert
            .That((await App.GetStoredCookbookAsync(sam, cookbook)).Sections.Count)
            .IsEqualTo(CookbookRules.MaxSections);
    }

    [Test]
    public async Task An_order_that_leaves_out_a_section_is_refused_and_nothing_changes()
    {
        var sam = await App.CreateHouseholdAsync();
        App.Clock.Set(Noon);
        var cookbook = await App.MakeCookbook(sam, "Weeknights");
        var a = await App.MakeRecipe(sam, "Ants");
        await App.Add(sam, cookbook, a);
        var soups = await App.MakeSection(sam, cookbook, "Soups");
        App.Clock.Set(Noon.AddMinutes(1));

        var refused = await App.SetCookbookOrderAsync(sam, cookbook, [a.Id]);

        await Assert.That(refused.HasError<CookbookOrderMismatch>()).IsTrue();
        var stored = await App.GetStoredCookbookAsync(sam, cookbook);
        await Assert.That(stored.UnsectionedRecipeIds).IsEquivalentTo([a.Id]);
        await Assert.That(stored.Sections.Select(s => s.Id)).IsEquivalentTo([soups.Id]);
        await Assert.That(stored.UpdatedAt).IsEqualTo(Noon);
    }

    [Test]
    public async Task A_recipe_deleted_or_taken_out_is_gone_from_its_section_and_the_rest_keep_their_order_and_sections()
    {
        var sam = await App.CreateHouseholdAsync();
        var cookbook = await App.MakeCookbook(sam, "Weeknights");
        var (a, b, c, d, e) = (
            await App.MakeRecipe(sam, "Ants"),
            await App.MakeRecipe(sam, "Beans"),
            await App.MakeRecipe(sam, "Chili"),
            await App.MakeRecipe(sam, "Dal"),
            await App.MakeRecipe(sam, "Eggs")
        );
        foreach (var recipe in new[] { a, b, c, d, e })
            await App.Add(sam, cookbook, recipe);
        var soups = await App.MakeSection(sam, cookbook, "Soups");
        var bakes = await App.MakeSection(sam, cookbook, "Bakes");
        await App.SetCookbookOrderAsync(
            sam,
            cookbook,
            [a.Id],
            (soups, [b.Id, c.Id]),
            (bakes, [d.Id, e.Id])
        );

        await App.Send<Result>(new DeleteRecipe(sam, b.Id));
        await App.Send<Result>(new RemoveRecipeFromCookbook(sam, cookbook.Id, e.Id));
        await App.Add(sam, cookbook, await App.MakeRecipe(sam, "Fish"));

        var stored = await App.GetStoredCookbookAsync(sam, cookbook);
        await Assert.That(stored.Sections.JoinSectionNames()).IsEqualTo("Soups, Bakes");
        await Assert.That(stored.Sections[0].RecipeIds).IsEquivalentTo([c.Id]);
        await Assert.That(stored.Sections[1].RecipeIds).IsEquivalentTo([d.Id]);
        await Assert.That(stored.UnsectionedRecipeIds.Count).IsEqualTo(2);
        await Assert.That(stored.UnsectionedRecipeIds[0]).IsEqualTo(a.Id);
        var opened = await App.OpenCookbookAsync(sam, cookbook);
        await Assert.That(opened.JoinTitles()).IsEqualTo("Ants, Fish, Chili, Dal");
    }

    [Test]
    public async Task Deleting_a_cookbook_with_sections_that_hold_recipes_keeps_the_recipes_and_other_cookbooks()
    {
        var sam = await App.CreateHouseholdAsync();
        var cookbook = await App.MakeCookbook(sam, "Weeknights");
        var other = await App.MakeCookbook(sam, "Sundays");
        var (a, b) = (await App.MakeRecipe(sam, "Ants"), await App.MakeRecipe(sam, "Beans"));
        foreach (var recipe in new[] { a, b })
        {
            await App.Add(sam, cookbook, recipe);
            await App.Add(sam, other, recipe);
        }
        var soups = await App.MakeSection(sam, cookbook, "Soups");
        var sundaySoups = await App.MakeSection(sam, other, "Soups");
        await App.SetCookbookOrderAsync(sam, cookbook, [], (soups, [a.Id, b.Id]));
        await App.SetCookbookOrderAsync(sam, other, [a.Id], (sundaySoups, [b.Id]));

        var deleted = await App.Send<Result>(new DeleteCookbook(sam, cookbook.Id));

        await Assert.That(deleted.IsSuccess).IsTrue();
        await Assert
            .That(
                (
                    await App.Send<Result<CookbookContents>>(new GetCookbook(sam, cookbook.Id))
                ).HasError<NoSuchCookbook>()
            )
            .IsTrue();
        await Assert
            .That((await App.Send<Result<Recipe>>(new GetRecipe(sam, a.Id))).IsSuccess)
            .IsTrue();
        var kept = await App.GetStoredCookbookAsync(sam, other);
        await Assert.That(kept.UnsectionedRecipeIds).IsEquivalentTo([a.Id]);
        await Assert.That(kept.Sections[0].RecipeIds).IsEquivalentTo([b.Id]);
    }

    [Test]
    public async Task A_section_or_cookbook_of_another_household_or_a_section_of_another_cookbook_is_not_found()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        App.Clock.Set(Noon);
        var cookbook = await App.MakeCookbook(sam, "Weeknights");
        var other = await App.MakeCookbook(sam, "Sundays");
        var a = await App.MakeRecipe(sam, "Ants");
        await App.Add(sam, cookbook, a);
        var soups = await App.MakeSection(sam, cookbook, "Soups");
        App.Clock.Set(Noon.AddMinutes(1));

        var foreign = new[]
        {
            (
                await App.Send<Result<CookbookSection>>(
                    new AddCookbookSection(alex, cookbook.Id, "Mine")
                )
            ).ToResult(),
            (
                await App.Send<Result<CookbookSection>>(
                    new RenameCookbookSection(alex, cookbook.Id, soups.Id, "Mine")
                )
            ).ToResult(),
            await App.Send<Result>(new RemoveCookbookSection(alex, cookbook.Id, soups.Id)),
            await App.Send<Result>(
                new SetCookbookOrder(alex, cookbook.Id, [a.Id], [new(soups.Id, [])])
            ),
        };
        var elsewhere = new[]
        {
            (
                await App.Send<Result<CookbookSection>>(
                    new RenameCookbookSection(sam, other.Id, soups.Id, "Mine")
                )
            ).ToResult(),
            await App.Send<Result>(new RemoveCookbookSection(sam, other.Id, soups.Id)),
            (
                await App.Send<Result<CookbookSection>>(
                    new RenameCookbookSection(sam, cookbook.Id, Guid.NewGuid(), "Mine")
                )
            ).ToResult(),
            await App.Send<Result>(new RemoveCookbookSection(sam, cookbook.Id, Guid.NewGuid())),
        };

        foreach (var refused in foreign)
            await Assert.That(refused.HasError<NoSuchCookbook>()).IsTrue();
        foreach (var refused in elsewhere)
            await Assert.That(refused.HasError<NoSuchCookbookSection>()).IsTrue();
        var stored = await App.GetStoredCookbookAsync(sam, cookbook);
        await Assert.That(stored.Sections.JoinSectionNames()).IsEqualTo("Soups");
        await Assert.That(stored.UpdatedAt).IsEqualTo(Noon);
        await Assert.That((await App.GetStoredCookbookAsync(sam, other)).Sections).IsEmpty();
    }
}
