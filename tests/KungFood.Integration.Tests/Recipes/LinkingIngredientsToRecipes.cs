using FluentResults;
using KungFood.Application.Cookbooks;
using KungFood.Application.CookbookSharing;
using KungFood.Application.Recipes;
using KungFood.Domain.CookbookSharing;
using KungFood.Domain.Households;
using KungFood.Domain.Recipes;
using KungFood.Integration.Tests.Cookbooks;
using KungFood.Integration.Tests.CookbookSharing;
using KungFood.Integration.Tests.UseCases;
using KungFood.Kitchen;

namespace KungFood.Integration.Tests.Recipes;

/// <summary>Ingredient lines that use another household recipe (issue 411).</summary>
public class LinkingIngredientsToRecipes
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private static IngredientGroupInput[] CreateGroupsUsing(Guid? recipeId, Guid? lineId = null) =>
        [
            new IngredientGroupInput(
                null,
                [
                    new IngredientLineInput(
                        "1 batch pizza dough",
                        null,
                        null,
                        null,
                        "pizza dough",
                        null,
                        Id: lineId,
                        SubRecipeId: recipeId
                    ),
                ]
            ),
        ];

    private static StepGroupInput[] CreateBakeSteps() =>
        [new StepGroupInput(null, [new("Bake it.")])];

    private async Task<Recipe> CreateRecipeUsingAsync(
        Caller who,
        string title,
        Guid? uses = null
    ) =>
        (
            await App.Send<Result<Recipe>>(
                new CreateRecipe(who, title, CreateGroupsUsing(uses), CreateBakeSteps())
            )
        ).Value;

    private Task<Result<Recipe>> UpdateRecipeUsingAsync(
        Caller who,
        Recipe current,
        Guid? uses,
        string? title = null
    ) =>
        App.Send<Result<Recipe>>(
            new UpdateRecipe(
                who,
                current.Id,
                current.Version,
                title ?? current.Title,
                CreateGroupsUsing(uses, current.IngredientGroups[0].Lines[0].Id),
                CreateBakeSteps()
            )
        );

    private async Task<Recipe> ReadAsync(Caller who, Guid id) =>
        (await App.Send<Result<Recipe>>(new GetRecipe(who, id))).Value;

    private static IngredientLine GetFirstLine(Recipe recipe) =>
        recipe.IngredientGroups[0].Lines[0];

    [Test]
    public async Task A_line_keeps_the_recipe_it_uses_and_a_read_gives_that_recipes_title_as_it_is_now()
    {
        var sam = await App.CreateHouseholdAsync();
        var dough = await CreateRecipeUsingAsync(sam, "Pizza dough");

        var pizza = await CreateRecipeUsingAsync(sam, "Pizza Margherita", dough.Id);
        await UpdateRecipeUsingAsync(sam, dough, null, "Pizza dough, rested");

        var read = await ReadAsync(sam, pizza.Id);
        await Assert.That(GetFirstLine(pizza).SubRecipeTitle).IsEqualTo("Pizza dough");
        await Assert.That(GetFirstLine(read).SubRecipeId).IsEqualTo(dough.Id);
        await Assert.That(GetFirstLine(read).SubRecipeTitle).IsEqualTo("Pizza dough, rested");
        await Assert.That(GetFirstLine(read).Text).IsEqualTo("1 batch pizza dough");
    }

    [Test]
    public async Task A_recipe_of_another_household_is_refused_at_the_line()
    {
        var (sam, alex) = await App.CreateTwoHouseholdsAsync();
        var theirs = await CreateRecipeUsingAsync(alex, "Pizza dough");

        var refused = await App.Send<Result<Recipe>>(
            new CreateRecipe(
                sam,
                "Pizza Margherita",
                CreateGroupsUsing(theirs.Id),
                CreateBakeSteps()
            )
        );

        var problem = (RecipeInvalid)refused.Errors.Single();
        await Assert.That(problem.Field).IsEqualTo("ingredientGroups[0].lines[0].subRecipeId");
        await Assert.That(problem.Reason).IsEqualTo("is not a recipe of this household");
    }

    [Test]
    public async Task An_update_that_makes_a_loop_is_refused_at_the_line_and_saves_nothing()
    {
        var sam = await App.CreateHouseholdAsync();
        var starter = await CreateRecipeUsingAsync(sam, "Starter");
        var dough = await CreateRecipeUsingAsync(sam, "Pizza dough", starter.Id);
        var pizza = await CreateRecipeUsingAsync(sam, "Pizza Margherita", dough.Id);
        var asked = await ReadAsync(sam, starter.Id);

        var refused = await UpdateRecipeUsingAsync(sam, asked, pizza.Id);

        var problem = (RecipeInvalid)refused.Errors.Single();
        await Assert.That(problem.Field).IsEqualTo("ingredientGroups[0].lines[0].subRecipeId");
        await Assert.That(problem.Reason).IsEqualTo("already uses this recipe");
        await Assert.That((await ReadAsync(sam, starter.Id)).Version).IsEqualTo(1);
    }

    [Test]
    public async Task Deleting_the_recipe_a_line_uses_leaves_the_line_with_its_text_and_no_new_version()
    {
        var sam = await App.CreateHouseholdAsync();
        var dough = await CreateRecipeUsingAsync(sam, "Pizza dough");
        var pizza = await CreateRecipeUsingAsync(sam, "Pizza Margherita", dough.Id);

        await App.Send<Result>(new DeleteRecipe(sam, dough.Id));

        var read = await ReadAsync(sam, pizza.Id);
        await Assert.That(GetFirstLine(read).Text).IsEqualTo("1 batch pizza dough");
        await Assert.That(GetFirstLine(read).SubRecipeId).IsNull();
        await Assert.That(read.Version).IsEqualTo(1);
        var versions = await App.Send<Result<IReadOnlyList<RecipeVersionListing>>>(
            new ListRecipeVersions(sam, pizza.Id)
        );
        await Assert.That(versions.Value.Count).IsEqualTo(1);
    }

    [Test]
    public async Task Restoring_a_version_keeps_the_link_while_the_recipe_is_there_and_drops_it_once_it_is_gone()
    {
        var sam = await App.CreateHouseholdAsync();
        var dough = await CreateRecipeUsingAsync(sam, "Pizza dough");
        var pizza = await CreateRecipeUsingAsync(sam, "Pizza Margherita", dough.Id);
        var unlinked = (await UpdateRecipeUsingAsync(sam, pizza, null)).Value;

        var kept = await App.Send<Result<Recipe>>(
            new RestoreRecipeVersion(sam, pizza.Id, 1, unlinked.Version)
        );
        var unlinkedAgain = (await UpdateRecipeUsingAsync(sam, kept.Value, null)).Value;
        await App.Send<Result>(new DeleteRecipe(sam, dough.Id));
        var dropped = await App.Send<Result<Recipe>>(
            new RestoreRecipeVersion(sam, pizza.Id, 1, unlinkedAgain.Version)
        );

        await Assert.That(GetFirstLine(kept.Value).SubRecipeId).IsEqualTo(dough.Id);
        await Assert.That(GetFirstLine(kept.Value).SubRecipeTitle).IsEqualTo("Pizza dough");
        await Assert.That(dropped.IsSuccess).IsTrue();
        await Assert.That(GetFirstLine(dropped.Value).SubRecipeId).IsNull();
        await Assert.That(GetFirstLine(dropped.Value).Text).IsEqualTo("1 batch pizza dough");
        await Assert.That(GetFirstLine(await ReadAsync(sam, pizza.Id)).SubRecipeId).IsNull();
    }

    [Test]
    public async Task A_household_editing_a_shared_cookbook_reads_the_link_and_its_save_keeps_it()
    {
        var (owner, editor) = await App.CreateTwoHouseholdsAsync();
        var dough = await CreateRecipeUsingAsync(owner, "Pizza dough");
        var pizza = await CreateRecipeUsingAsync(owner, "Pizza Margherita", dough.Id);
        var cookbook = await App.MakeCookbook(owner, "Weeknights");
        await App.Add(owner, cookbook, pizza);
        await App.AcceptAsync(
            editor,
            await App.LinkAsync(owner, cookbook, CookbookShareRole.Editor)
        );
        var seen = (
            await App.Send<Result<Recipe>>(new GetSharedRecipe(editor, cookbook.Id, pizza.Id))
        ).Value;

        var saved = await App.Send<Result<Recipe>>(
            new UpdateSharedRecipe(
                editor,
                cookbook.Id,
                pizza.Id,
                seen.Version,
                seen.Title,
                [
                    new IngredientGroupInput(
                        null,
                        [
                            new IngredientLineInput(
                                "1 batch pizza dough, rested",
                                null,
                                null,
                                null,
                                "pizza dough",
                                null,
                                Id: GetFirstLine(seen).Id,
                                SubRecipeId: GetFirstLine(seen).SubRecipeId
                            ),
                        ],
                        seen.IngredientGroups[0].Id
                    ),
                ],
                [
                    new StepGroupInput(
                        null,
                        [new StepInput("Bake it.", seen.StepGroups[0].Steps[0].Id)],
                        seen.StepGroups[0].Id
                    ),
                ]
            )
        );

        await Assert.That(GetFirstLine(seen).SubRecipeTitle).IsEqualTo("Pizza dough");
        await Assert.That(GetFirstLine(saved.Value).SubRecipeId).IsEqualTo(dough.Id);
        await Assert.That(GetFirstLine(saved.Value).SubRecipeTitle).IsEqualTo("Pizza dough");
        await Assert
            .That(GetFirstLine(await ReadAsync(owner, pizza.Id)).SubRecipeId)
            .IsEqualTo(dough.Id);
    }

    [Test]
    public async Task A_line_carries_the_factor_from_the_linked_recipes_yield_on_a_read_and_on_a_save()
    {
        var sam = await App.CreateHouseholdAsync();
        var dough = (
            await App.Send<Result<Recipe>>(
                new CreateRecipe(
                    sam,
                    "Pizza dough",
                    CreateGroupsUsing(null),
                    CreateBakeSteps(),
                    Facts: new RecipeFactsInput(new YieldInput(4, 1, null, null, "cups"))
                )
            )
        ).Value;

        var saved = await App.Send<Result<Recipe>>(
            new CreateRecipe(
                sam,
                "Pizza Margherita",
                [
                    new IngredientGroupInput(
                        null,
                        [
                            new IngredientLineInput(
                                "2 cups pizza dough",
                                2,
                                1,
                                "cup",
                                "pizza dough",
                                null,
                                SubRecipeId: dough.Id
                            ),
                        ]
                    ),
                ],
                CreateBakeSteps()
            )
        );
        var read = await ReadAsync(sam, saved.Value.Id);

        await Assert.That(GetFirstLine(saved.Value).SubRecipeScale).IsEqualTo(new Rational(1, 2));
        await Assert.That(GetFirstLine(read).SubRecipeScale).IsEqualTo(new Rational(1, 2));
    }
}
