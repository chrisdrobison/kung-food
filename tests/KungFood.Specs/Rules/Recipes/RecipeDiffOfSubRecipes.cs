using KungFood.Domain.Recipes;

namespace KungFood.Specs.Rules.Recipes;

public class RecipeDiffOfSubRecipes
{
    private static readonly Guid LineId = Guid.NewGuid();
    private static readonly Guid Dough = Guid.NewGuid();
    private static readonly Guid Starter = Guid.NewGuid();
    private static readonly DateTimeOffset At = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    private static Recipe CreatePizzaRecipe(Guid? uses) =>
        new(
            Guid.NewGuid(),
            "Pizza Margherita",
            [
                new IngredientGroup(
                    Guid.NewGuid(),
                    null,
                    [
                        new IngredientLine(LineId, "1 batch pizza dough", null, null, null)
                        {
                            SubRecipeId = uses,
                        },
                    ]
                ),
            ],
            [],
            At,
            At,
            1
        );

    private static IReadOnlyList<RecipeChange> Changes(Guid? before, Guid? after)
    {
        var old = CreatePizzaRecipe(before);
        var now = old with
        {
            IngredientGroups =
            [
                old.IngredientGroups[0] with
                {
                    Lines = [old.IngredientGroups[0].Lines[0] with { SubRecipeId = after }],
                },
            ],
        };
        return RecipeDiff.Compare(old, now);
    }

    [Test]
    public async Task Linking_a_line_is_one_change_of_the_line()
    {
        var changes = Changes(null, Dough);

        var change = changes.OfType<IngredientSubRecipeChanged>().Single();
        await Assert.That(changes).Count().IsEqualTo(1);
        await Assert.That(change.Before.SubRecipeId).IsNull();
        await Assert.That(change.After.SubRecipeId).IsEqualTo(Dough);
    }

    [Test]
    public async Task Changing_the_linked_recipe_is_one_change_of_the_line()
    {
        var change = Changes(Dough, Starter).OfType<IngredientSubRecipeChanged>().Single();

        await Assert.That(change.Before.SubRecipeId).IsEqualTo(Dough);
        await Assert.That(change.After.SubRecipeId).IsEqualTo(Starter);
    }

    [Test]
    public async Task Removing_the_link_is_one_change_of_the_line()
    {
        var change = Changes(Dough, null).OfType<IngredientSubRecipeChanged>().Single();

        await Assert.That(change.Before.SubRecipeId).IsEqualTo(Dough);
        await Assert.That(change.After.SubRecipeId).IsNull();
    }

    [Test]
    public async Task The_same_link_is_no_change()
    {
        await Assert.That(Changes(Dough, Dough)).IsEmpty();
    }
}
