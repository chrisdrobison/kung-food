using FluentResults;
using KungFood.Application.Recipes;
using KungFood.Domain.Households;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.UseCases;
using KungFood.Kitchen;
using static KungFood.Integration.Tests.Recipes.RecipeHistoryScenes;

namespace KungFood.Integration.Tests.Recipes;

public class ReadingRecipeHistory
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    [Test]
    public async Task A_recipe_saved_three_times_lists_three_versions_newest_first_with_who_and_when()
    {
        var (owner, newcomer) = await App.CreateTwoHouseholdsAsync();
        var sam = owner;
        var alex = await JoinAsync(App, owner, newcomer);
        var first = await CreatePancakes(App, sam);
        App.Clock.Advance(TimeSpan.FromMinutes(5));
        var second = (await Save(App, alex, first, "Fluffy pancakes")).Value;
        App.Clock.Advance(TimeSpan.FromMinutes(5));
        var third = (await Save(App, sam, second, "Fluffy pancakes!")).Value;

        var listed = await App.Send<Result<IReadOnlyList<RecipeVersionListing>>>(
            new ListRecipeVersions(sam, first.Id)
        );

        await Assert.That(listed.Value.Select(v => v.Version)).IsEquivalentTo([3, 2, 1]);
        await Assert.That(listed.Value.Select(v => v.SavedByName!)).IsEquivalentTo(["A", "B", "A"]);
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
        var sam = await App.CreateHouseholdAsync();
        var first = await CreatePancakes(App, sam);
        var batter = first.IngredientGroups[0];
        var second = (
            await Save(
                App,
                sam,
                first,
                "Pancakes",
                [
                    new IngredientGroupInput(
                        "Batter",
                        [WithAmount(batter.Lines[0], 5, 2), ToDraft(batter.Lines[1])],
                        batter.Id
                    ),
                ]
            )
        ).Value;

        var restored = await App.Send<Result<Recipe>>(
            new RestoreRecipeVersion(sam, first.Id, 1, second.Version)
        );

        var read = (await App.Send<Result<Recipe>>(new GetRecipe(sam, first.Id))).Value;
        var listed = (
            await App.Send<Result<IReadOnlyList<RecipeVersionListing>>>(
                new ListRecipeVersions(sam, first.Id)
            )
        ).Value;
        var back = await App.Send<Result<IReadOnlyList<RecipeChange>>>(
            new CompareRecipeVersions(sam, first.Id, 1, 3)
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
        var sam = await App.CreateHouseholdAsync();
        var first = await CreatePancakes(App, sam);
        var batter = first.IngredientGroups[0];
        var second = (
            await Save(
                App,
                sam,
                first,
                "Pancakes",
                [new IngredientGroupInput("Batter", [ToDraft(batter.Lines[0])], batter.Id)]
            )
        ).Value;

        await App.Send<Result<Recipe>>(new RestoreRecipeVersion(sam, first.Id, 1, second.Version));

        var read = (await App.Send<Result<Recipe>>(new GetRecipe(sam, first.Id))).Value;
        await Assert.That(second.IngredientGroups).Count().IsEqualTo(1);
        await Assert.That(read.IngredientGroups).IsEquivalentTo(first.IngredientGroups);
    }

    [Test]
    public async Task A_stale_expected_version_refuses_the_restore_and_changes_nothing()
    {
        var sam = await App.CreateHouseholdAsync();
        var first = await CreatePancakes(App, sam);
        var second = (await Save(App, sam, first, "Fluffy")).Value;

        var refused = await App.Send<Result<Recipe>>(new RestoreRecipeVersion(sam, first.Id, 1, 1));
        var unversioned = await App.Send<Result<Recipe>>(
            new RestoreRecipeVersion(sam, first.Id, 1, null)
        );

        var read = (await App.Send<Result<Recipe>>(new GetRecipe(sam, first.Id))).Value;
        await Assert.That(refused.HasError<RecipeVersionConflict>()).IsTrue();
        await Assert.That(((RecipeInvalid)unversioned.Errors.Single()).Field).IsEqualTo("version");
        await Assert
            .That(RecipeShape.DescribeRecipeContent(read))
            .IsEqualTo(RecipeShape.DescribeRecipeContent(second));
    }

    [Test]
    public async Task Restoring_a_version_that_was_never_saved_is_refused()
    {
        var sam = await App.CreateHouseholdAsync();
        var first = await CreatePancakes(App, sam);

        var refused = await App.Send<Result<Recipe>>(new RestoreRecipeVersion(sam, first.Id, 7, 1));

        await Assert.That(refused.HasError<NoSuchRecipeVersion>()).IsTrue();
    }

    [Test]
    public async Task Another_household_cannot_list_compare_or_restore()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        var first = await CreatePancakes(App, sam);
        var second = (await Save(App, sam, first, "Fluffy")).Value;

        var listed = await App.Send<Result<IReadOnlyList<RecipeVersionListing>>>(
            new ListRecipeVersions(alex, first.Id)
        );
        var compared = await App.Send<Result<IReadOnlyList<RecipeChange>>>(
            new CompareRecipeVersions(alex, first.Id, 1, 2)
        );
        var restored = await App.Send<Result<Recipe>>(
            new RestoreRecipeVersion(alex, first.Id, 1, 2)
        );

        var read = (await App.Send<Result<Recipe>>(new GetRecipe(sam, first.Id))).Value;
        await Assert.That(listed.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(compared.HasError<NoSuchRecipe>()).IsTrue();
        await Assert.That(restored.HasError<NoSuchRecipe>()).IsTrue();
        await Assert
            .That(RecipeShape.DescribeRecipeContent(read))
            .IsEqualTo(RecipeShape.DescribeRecipeContent(second));
    }

    [Test]
    public async Task Comparing_a_version_that_was_never_saved_is_refused()
    {
        var sam = await App.CreateHouseholdAsync();
        var first = await CreatePancakes(App, sam);

        var compared = await App.Send<Result<IReadOnlyList<RecipeChange>>>(
            new CompareRecipeVersions(sam, first.Id, 1, 9)
        );

        await Assert.That(compared.HasError<NoSuchRecipeVersion>()).IsTrue();
    }

    [Test]
    public async Task An_exact_third_and_a_range_survive_a_restore()
    {
        var sam = await App.CreateHouseholdAsync();
        var created = (
            await App.Send<Result<Recipe>>(
                new CreateRecipe(
                    sam,
                    "Dressing",
                    [
                        new IngredientGroupInput(
                            null,
                            [
                                new IngredientLineInput("1/3 cup oil", 1, 3, "cup", "oil", null),
                                new IngredientLineInput(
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
        var changed = (await Save(App, sam, created, "Dressing", [])).Value;

        await App.Send<Result<Recipe>>(
            new RestoreRecipeVersion(sam, created.Id, 1, changed.Version)
        );

        var read = (await App.Send<Result<Recipe>>(new GetRecipe(sam, created.Id))).Value;
        var lines = read.IngredientGroups.Single().Lines;
        await Assert
            .That(lines[0].Quantity)
            .IsEqualTo(Quantity.Exact(new Rational(1, 3), Unit.Cup));
        await Assert.That(lines[1].Quantity!.Kind).IsEqualTo(QuantityKind.Range);
    }
}
