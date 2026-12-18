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

// Issue 411: an ingredient line names another recipe of the household as what it uses.
public class LinkingIngredientsToRecipes
{
    [ClassDataSource<UseCaseSystem>(Shared = SharedType.PerTestSession)]
    public required UseCaseSystem App { get; init; }

    private static IngredientGroupDraft[] Uses(Guid? recipeId, Guid? lineId = null) =>
        [
            new IngredientGroupDraft(
                null,
                [
                    new IngredientLineDraft(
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

    private static StepGroupDraft[] Bake() => [new StepGroupDraft(null, [new("Bake it.")])];

    private async Task<Recipe> MadeAsync(Caller who, string title, Guid? uses = null) =>
        (await App.Send<Result<Recipe>>(new CreateRecipe(who, title, Uses(uses), Bake()))).Value;

    private Task<Result<Recipe>> ChangedAsync(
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
                Uses(uses, current.IngredientGroups[0].Lines[0].Id),
                Bake()
            )
        );

    private async Task<Recipe> ReadAsync(Caller who, Guid id) =>
        (await App.Send<Result<Recipe>>(new GetRecipe(who, id))).Value;

    private static IngredientLine Line(Recipe recipe) => recipe.IngredientGroups[0].Lines[0];

    [Test]
    public async Task A_line_keeps_the_recipe_it_uses_and_a_read_gives_that_recipes_title_as_it_is_now()
    {
        var sam = await App.NewHouseholdAsync();
        var dough = await MadeAsync(sam, "Pizza dough");

        var pizza = await MadeAsync(sam, "Pizza Margherita", dough.Id);
        await ChangedAsync(sam, dough, null, "Pizza dough, rested");

        var read = await ReadAsync(sam, pizza.Id);
        await Assert.That(Line(pizza).SubRecipeTitle).IsEqualTo("Pizza dough");
        await Assert.That(Line(read).SubRecipeId).IsEqualTo(dough.Id);
        await Assert.That(Line(read).SubRecipeTitle).IsEqualTo("Pizza dough, rested");
        await Assert.That(Line(read).Text).IsEqualTo("1 batch pizza dough");
    }

    [Test]
    public async Task A_recipe_of_another_household_is_refused_at_the_line()
    {
        var (sam, alex) = await App.TwoHouseholdsAsync();
        var theirs = await MadeAsync(alex, "Pizza dough");

        var refused = await App.Send<Result<Recipe>>(
            new CreateRecipe(sam, "Pizza Margherita", Uses(theirs.Id), Bake())
        );

        var problem = (RecipeInvalid)refused.Errors.Single();
        await Assert.That(problem.Field).IsEqualTo("ingredientGroups[0].lines[0].subRecipeId");
        await Assert.That(problem.Reason).IsEqualTo("is not a recipe of this household");
    }

    [Test]
    public async Task An_update_that_makes_a_loop_is_refused_at_the_line_and_saves_nothing()
    {
        var sam = await App.NewHouseholdAsync();
        var starter = await MadeAsync(sam, "Starter");
        var dough = await MadeAsync(sam, "Pizza dough", starter.Id);
        var pizza = await MadeAsync(sam, "Pizza Margherita", dough.Id);
        var asked = await ReadAsync(sam, starter.Id);

        var refused = await ChangedAsync(sam, asked, pizza.Id);

        var problem = (RecipeInvalid)refused.Errors.Single();
        await Assert.That(problem.Field).IsEqualTo("ingredientGroups[0].lines[0].subRecipeId");
        await Assert.That(problem.Reason).IsEqualTo("already uses this recipe");
        await Assert.That((await ReadAsync(sam, starter.Id)).Version).IsEqualTo(1);
    }

    [Test]
    public async Task Deleting_the_recipe_a_line_uses_leaves_the_line_with_its_text_and_no_new_version()
    {
        var sam = await App.NewHouseholdAsync();
        var dough = await MadeAsync(sam, "Pizza dough");
        var pizza = await MadeAsync(sam, "Pizza Margherita", dough.Id);

        await App.Send<Result>(new DeleteRecipe(sam, dough.Id));

        var read = await ReadAsync(sam, pizza.Id);
        await Assert.That(Line(read).Text).IsEqualTo("1 batch pizza dough");
        await Assert.That(Line(read).SubRecipeId).IsNull();
        await Assert.That(read.Version).IsEqualTo(1);
        var versions = await App.Send<Result<IReadOnlyList<RecipeVersionListing>>>(
            new ListRecipeVersions(sam, pizza.Id)
        );
        await Assert.That(versions.Value.Count).IsEqualTo(1);
    }

    [Test]
    public async Task Restoring_a_version_keeps_the_link_while_the_recipe_is_there_and_drops_it_once_it_is_gone()
    {
        var sam = await App.NewHouseholdAsync();
        var dough = await MadeAsync(sam, "Pizza dough");
        var pizza = await MadeAsync(sam, "Pizza Margherita", dough.Id);
        var unlinked = (await ChangedAsync(sam, pizza, null)).Value;

        var kept = await App.Send<Result<Recipe>>(
            new RestoreRecipeVersion(sam, pizza.Id, 1, unlinked.Version)
        );
        var unlinkedAgain = (await ChangedAsync(sam, kept.Value, null)).Value;
        await App.Send<Result>(new DeleteRecipe(sam, dough.Id));
        var dropped = await App.Send<Result<Recipe>>(
            new RestoreRecipeVersion(sam, pizza.Id, 1, unlinkedAgain.Version)
        );

        await Assert.That(Line(kept.Value).SubRecipeId).IsEqualTo(dough.Id);
        await Assert.That(Line(kept.Value).SubRecipeTitle).IsEqualTo("Pizza dough");
        await Assert.That(dropped.IsSuccess).IsTrue();
        await Assert.That(Line(dropped.Value).SubRecipeId).IsNull();
        await Assert.That(Line(dropped.Value).Text).IsEqualTo("1 batch pizza dough");
        await Assert.That(Line(await ReadAsync(sam, pizza.Id)).SubRecipeId).IsNull();
    }

    [Test]
    public async Task A_household_editing_a_shared_cookbook_reads_the_link_and_its_save_keeps_it()
    {
        var (owner, editor) = await App.TwoHouseholdsAsync();
        var dough = await MadeAsync(owner, "Pizza dough");
        var pizza = await MadeAsync(owner, "Pizza Margherita", dough.Id);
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
                    new IngredientGroupDraft(
                        null,
                        [
                            new IngredientLineDraft(
                                "1 batch pizza dough, rested",
                                null,
                                null,
                                null,
                                "pizza dough",
                                null,
                                Id: Line(seen).Id,
                                SubRecipeId: Line(seen).SubRecipeId
                            ),
                        ],
                        seen.IngredientGroups[0].Id
                    ),
                ],
                [
                    new StepGroupDraft(
                        null,
                        [new StepDraft("Bake it.", seen.StepGroups[0].Steps[0].Id)],
                        seen.StepGroups[0].Id
                    ),
                ]
            )
        );

        await Assert.That(Line(seen).SubRecipeTitle).IsEqualTo("Pizza dough");
        await Assert.That(Line(saved.Value).SubRecipeId).IsEqualTo(dough.Id);
        await Assert.That(Line(saved.Value).SubRecipeTitle).IsEqualTo("Pizza dough");
        await Assert.That(Line(await ReadAsync(owner, pizza.Id)).SubRecipeId).IsEqualTo(dough.Id);
    }

    [Test]
    public async Task A_line_carries_the_factor_from_the_linked_recipes_yield_on_a_read_and_on_a_save()
    {
        var sam = await App.NewHouseholdAsync();
        var dough = (
            await App.Send<Result<Recipe>>(
                new CreateRecipe(
                    sam,
                    "Pizza dough",
                    Uses(null),
                    Bake(),
                    Facts: new RecipeFactsDraft(new YieldDraft(4, 1, null, null, "cups"))
                )
            )
        ).Value;

        var saved = await App.Send<Result<Recipe>>(
            new CreateRecipe(
                sam,
                "Pizza Margherita",
                [
                    new IngredientGroupDraft(
                        null,
                        [
                            new IngredientLineDraft(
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
                Bake()
            )
        );
        var read = await ReadAsync(sam, saved.Value.Id);

        await Assert.That(Line(saved.Value).SubRecipeScale).IsEqualTo(new Rational(1, 2));
        await Assert.That(Line(read).SubRecipeScale).IsEqualTo(new Rational(1, 2));
    }
}
