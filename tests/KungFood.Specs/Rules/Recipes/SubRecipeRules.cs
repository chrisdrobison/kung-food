using KungFood.Domain.Recipes;

namespace KungFood.Specs.Rules.Recipes;

public class SubRecipeRules
{
    private static readonly Guid Margherita = Guid.NewGuid();
    private static readonly Guid Dough = Guid.NewGuid();
    private static readonly Guid Starter = Guid.NewGuid();
    private static readonly IReadOnlySet<Guid> Household = new HashSet<Guid>
    {
        Margherita,
        Dough,
        Starter,
    };

    [Test]
    public async Task A_recipe_of_the_household_that_does_not_use_this_one_may_be_linked()
    {
        var links = new SubRecipeLink[] { new(Margherita, Dough) };

        await Assert.That(SubRecipes.ExplainRefusal(Margherita, Dough, Household, links)).IsNull();
        await Assert.That(SubRecipes.ExplainRefusal(Dough, Starter, Household, links)).IsNull();
    }

    [Test]
    public async Task A_recipe_that_is_not_of_the_household_is_refused()
    {
        var refusal = SubRecipes.ExplainRefusal(Margherita, Guid.NewGuid(), Household, []);

        await Assert.That(refusal).IsEqualTo("is not a recipe of this household");
    }

    [Test]
    public async Task A_recipe_may_not_use_itself()
    {
        var refusal = SubRecipes.ExplainRefusal(Dough, Dough, Household, []);

        await Assert.That(refusal).IsEqualTo("cannot be this recipe");
    }

    [Test]
    public async Task A_recipe_that_uses_this_one_directly_is_refused()
    {
        var refusal = SubRecipes.ExplainRefusal(
            Dough,
            Margherita,
            Household,
            [new(Margherita, Dough)]
        );

        await Assert.That(refusal).IsEqualTo("already uses this recipe");
    }

    [Test]
    public async Task A_recipe_that_uses_this_one_through_other_links_is_refused()
    {
        var refusal = SubRecipes.ExplainRefusal(
            Starter,
            Margherita,
            Household,
            [new(Margherita, Dough), new(Dough, Starter)]
        );

        await Assert.That(refusal).IsEqualTo("already uses this recipe");
    }

    [Test]
    public async Task Links_that_already_form_a_loop_do_not_hang_the_check()
    {
        var other = Guid.NewGuid();
        var household = new HashSet<Guid>(Household) { other };

        var refusal = SubRecipes.ExplainRefusal(
            other,
            Margherita,
            household,
            [new(Margherita, Dough), new(Dough, Margherita)]
        );

        await Assert.That(refusal).IsNull();
    }
}
