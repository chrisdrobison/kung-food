using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Domain.Recipes;
using KungFood.Kitchen;
using KungFood.Specs.Eaters;
using KungFood.Specs.Households;
using static KungFood.Specs.Recipes.RecipeHistoryFixtures;

namespace KungFood.Specs.Recipes;

public class RecipeHistory
{
    [Test]
    public async Task A_recipe_saved_three_times_lists_three_versions_newest_first_with_who_and_when()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var clock = system.Fake<FakeClock>();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var alex = await JoinAsync(
            system,
            sam,
            await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex")
        );
        var first = await CreatePancakes(system, sam.Caller);
        clock.Advance(TimeSpan.FromMinutes(5));
        var second = (await Save(system, alex.Caller, first, "Fluffy pancakes")).Value;
        clock.Advance(TimeSpan.FromMinutes(5));
        var third = (await Save(system, sam.Caller, second, "Fluffy pancakes!")).Value;

        var listed = await system.Send<Result<IReadOnlyList<RecipeVersionListing>>>(
            new ListRecipeVersions(sam.Caller, first.Id)
        );

        await Assert.That(listed.Value.Select(v => v.Version)).IsEquivalentTo([3, 2, 1]);
        await Assert
            .That(listed.Value.Select(v => v.SavedByName!))
            .IsEquivalentTo(["Sam", "Alex", "Sam"]);
        await Assert
            .That(listed.Value.Select(v => v.SavedBy))
            .IsEquivalentTo([sam.AccountId, alex.AccountId, sam.AccountId]);
        await Assert
            .That(listed.Value.Select(v => v.SavedAt))
            .IsEquivalentTo([third.UpdatedAt, second.UpdatedAt, first.UpdatedAt]);
        await Assert.That(listed.Value[0].SavedAt).IsGreaterThan(listed.Value[2].SavedAt);
    }

    [Test]
    public async Task Restoring_an_earlier_version_matches_it_and_is_itself_a_new_version()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var first = await CreatePancakes(system, sam.Caller);
        var batter = first.IngredientGroups[0];
        var second = (
            await Save(
                system,
                sam.Caller,
                first,
                "Pancakes",
                [
                    new IngredientGroupDraft(
                        "Batter",
                        [WithAmount(batter.Lines[0], 5, 2), Keep(batter.Lines[1])],
                        batter.Id
                    ),
                ]
            )
        ).Value;

        var restored = await system.Send<Result<Recipe>>(
            new RestoreRecipeVersion(sam.Caller, first.Id, 1, second.Version)
        );

        var read = (await system.Send<Result<Recipe>>(new GetRecipe(sam.Caller, first.Id))).Value;
        var listed = (
            await system.Send<Result<IReadOnlyList<RecipeVersionListing>>>(
                new ListRecipeVersions(sam.Caller, first.Id)
            )
        ).Value;
        var back = await system.Send<Result<IReadOnlyList<RecipeChange>>>(
            new CompareRecipeVersions(sam.Caller, first.Id, 1, 3)
        );
        await Assert.That(restored.IsSuccess).IsTrue();
        await Assert.That(read.Version).IsEqualTo(3);
        await Assert.That(read.IngredientGroups).IsEquivalentTo(first.IngredientGroups);
        await Assert.That(read.StepGroups).IsEquivalentTo(first.StepGroups);
        await Assert.That(read.Title).IsEqualTo(first.Title);
        await Assert.That(read.CreatedAt).IsEqualTo(first.CreatedAt);
        await Assert.That(listed.Select(v => v.Version)).IsEquivalentTo([3, 2, 1]);
        await Assert.That(back.Value).IsEmpty();
    }

    [Test]
    public async Task Restoring_brings_back_a_line_that_was_removed_with_its_id()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var first = await CreatePancakes(system, sam.Caller);
        var batter = first.IngredientGroups[0];
        var second = (
            await Save(
                system,
                sam.Caller,
                first,
                "Pancakes",
                [new IngredientGroupDraft("Batter", [Keep(batter.Lines[0])], batter.Id)]
            )
        ).Value;

        await system.Send<Result<Recipe>>(
            new RestoreRecipeVersion(sam.Caller, first.Id, 1, second.Version)
        );

        var read = (await system.Send<Result<Recipe>>(new GetRecipe(sam.Caller, first.Id))).Value;
        await Assert.That(second.IngredientGroups).Count().IsEqualTo(1);
        await Assert.That(read.IngredientGroups).IsEquivalentTo(first.IngredientGroups);
    }

    [Test]
    public async Task A_stale_expected_version_refuses_the_restore_and_changes_nothing()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var first = await CreatePancakes(system, sam.Caller);
        var second = (await Save(system, sam.Caller, first, "Fluffy")).Value;

        var refused = await system.Send<Result<Recipe>>(
            new RestoreRecipeVersion(sam.Caller, first.Id, 1, 1)
        );
        var unversioned = await system.Send<Result<Recipe>>(
            new RestoreRecipeVersion(sam.Caller, first.Id, 1, null)
        );

        var read = (await system.Send<Result<Recipe>>(new GetRecipe(sam.Caller, first.Id))).Value;
        await Assert.That(refused.HasError<RecipeChanged>()).IsTrue();
        await Assert.That(((RecipeInvalid)unversioned.Errors.Single()).Field).IsEqualTo("version");
        await Assert.That(RecipeShape.Of(read)).IsEqualTo(RecipeShape.Of(second));
    }

    [Test]
    public async Task Restoring_a_version_that_was_never_saved_is_refused()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var first = await CreatePancakes(system, sam.Caller);

        var refused = await system.Send<Result<Recipe>>(
            new RestoreRecipeVersion(sam.Caller, first.Id, 7, 1)
        );

        await Assert.That(refused.HasError<NoSuchRecipeVersion>()).IsTrue();
    }

    [Test]
    public async Task Another_household_cannot_list_compare_or_restore()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var alex = await SignedUpAccount.RegisterAsync(system, "alex@example.com", "Alex");
        var first = await CreatePancakes(system, sam.Caller);
        var second = (await Save(system, sam.Caller, first, "Fluffy")).Value;

        var listed = await system.Send<Result<IReadOnlyList<RecipeVersionListing>>>(
            new ListRecipeVersions(alex.Caller, first.Id)
        );
        var compared = await system.Send<Result<IReadOnlyList<RecipeChange>>>(
            new CompareRecipeVersions(alex.Caller, first.Id, 1, 2)
        );
        var restored = await system.Send<Result<Recipe>>(
            new RestoreRecipeVersion(alex.Caller, first.Id, 1, 2)
        );

        var read = (await system.Send<Result<Recipe>>(new GetRecipe(sam.Caller, first.Id))).Value;
        await Assert.That(listed.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(compared.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(restored.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(RecipeShape.Of(read)).IsEqualTo(RecipeShape.Of(second));
    }

    [Test]
    public async Task Comparing_a_version_that_was_never_saved_is_refused()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var first = await CreatePancakes(system, sam.Caller);

        var compared = await system.Send<Result<IReadOnlyList<RecipeChange>>>(
            new CompareRecipeVersions(sam.Caller, first.Id, 1, 9)
        );

        await Assert.That(compared.HasError<NoSuchRecipeVersion>()).IsTrue();
    }

    [Test]
    public async Task An_exact_third_and_a_range_survive_a_restore()
    {
        await using var system = await AccountsAndHouseholds.StartAsync();
        var sam = await SignedUpAccount.RegisterAsync(system, "sam@example.com", "Sam");
        var created = (
            await system.Send<Result<Recipe>>(
                new CreateRecipe(
                    sam.Caller,
                    "Dressing",
                    [
                        new IngredientGroupDraft(
                            null,
                            [
                                new IngredientLineDraft("1/3 cup oil", 1, 3, "cup", "oil", null),
                                new IngredientLineDraft(
                                    "1-2 tbsp lemon",
                                    1,
                                    1,
                                    "tbsp",
                                    "lemon",
                                    null,
                                    2,
                                    1
                                ),
                            ]
                        ),
                    ],
                    []
                )
            )
        ).Value;
        var changed = (await Save(system, sam.Caller, created, "Dressing", [])).Value;

        await system.Send<Result<Recipe>>(
            new RestoreRecipeVersion(sam.Caller, created.Id, 1, changed.Version)
        );

        var read = (await system.Send<Result<Recipe>>(new GetRecipe(sam.Caller, created.Id))).Value;
        var lines = read.IngredientGroups.Single().Lines;
        await Assert
            .That(lines[0].Quantity)
            .IsEqualTo(Quantity.Exact(new Rational(1, 3), Unit.Cup));
        await Assert.That(lines[1].Quantity!.Kind).IsEqualTo(QuantityKind.Range);
    }
}
