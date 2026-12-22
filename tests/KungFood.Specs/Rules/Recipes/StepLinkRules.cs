using KungFood.Domain.Recipes;

namespace KungFood.Specs.Rules.Recipes;

public class StepLinkRules
{
    private static readonly Guid Eggs = Guid.NewGuid();
    private static readonly Guid Flour = Guid.NewGuid();
    private static readonly IReadOnlySet<Guid> Known = new HashSet<Guid> { Eggs, Flour };

    [Test]
    public async Task Links_inside_the_text_that_do_not_overlap_are_fine_even_when_they_touch()
    {
        var problem = RecipeRules.FindFirstLinkProblem(
            "Whisk eggs flour",
            [new(Eggs, 6, 4), new(Flour, 10, 6)],
            Known
        );

        await Assert.That(problem).IsNull();
    }

    [Test]
    public async Task A_link_may_cover_the_whole_text()
    {
        await Assert
            .That(RecipeRules.FindFirstLinkProblem("eggs", [new(Eggs, 0, 4)], Known))
            .IsNull();
    }

    [Test]
    [Arguments(-1, 2, "start")]
    [Arguments(5, 1, "start")]
    [Arguments(0, 0, "length")]
    [Arguments(0, -3, "length")]
    [Arguments(3, 2, "length")]
    public async Task A_span_outside_the_text_or_empty_is_a_problem(
        int start,
        int length,
        string member
    )
    {
        var problem = RecipeRules.FindFirstLinkProblem("abcd", [new(Eggs, start, length)], Known);

        await Assert.That(problem!.Member).IsEqualTo(member);
        await Assert.That(problem.Index).IsEqualTo(0);
    }

    [Test]
    public async Task A_line_that_is_not_in_the_recipe_is_a_problem_before_the_span_is_looked_at()
    {
        var problem = RecipeRules.FindFirstLinkProblem("abcd", [new(Guid.NewGuid(), -5, 0)], Known);

        await Assert.That(problem!.Member).IsEqualTo("lineId");
    }

    [Test]
    public async Task Overlapping_spans_are_a_problem_whatever_order_they_come_in()
    {
        var later = RecipeRules.FindFirstLinkProblem(
            "abcdefgh",
            [new(Eggs, 4, 3), new(Flour, 2, 3)],
            Known
        );

        await Assert.That(later!.Index).IsEqualTo(1);
        await Assert.That(later.Member).IsEqualTo("start");
    }

    [Test]
    public async Task Steps_with_the_same_text_and_the_same_links_are_equal()
    {
        var id = Guid.NewGuid();

        await Assert
            .That(new Step(id, "Whisk eggs", [new(Eggs, 6, 4)]))
            .IsEqualTo(new Step(id, "Whisk eggs", [new(Eggs, 6, 4)]));
        await Assert
            .That(new Step(id, "Whisk eggs", [new(Eggs, 6, 4)]))
            .IsNotEqualTo(new Step(id, "Whisk eggs", [new(Eggs, 6, 3)]));
        await Assert.That(new Step(id, "Whisk eggs")).IsEqualTo(new Step(id, "Whisk eggs", []));
    }

    [Test]
    public async Task A_step_whose_links_changed_is_one_change_and_an_unchanged_step_is_none()
    {
        var id = Guid.NewGuid();
        var before = CreateRecipe(new Step(id, "Whisk eggs", [new(Eggs, 6, 4)]));

        var same = RecipeDiff.Compare(
            before,
            CreateRecipe(new Step(id, "Whisk eggs", [new(Eggs, 6, 4)]))
        );
        var dropped = RecipeDiff.Compare(before, CreateRecipe(new Step(id, "Whisk eggs", [])));
        var moved = RecipeDiff.Compare(
            before,
            CreateRecipe(new Step(id, "Whisk eggs eggs", [new(Eggs, 11, 4)]))
        );

        await Assert.That(same).IsEmpty();
        await Assert.That(dropped.Single()).IsTypeOf<StepLinksChanged>();
        await Assert.That(moved.Single()).IsTypeOf<StepTextChanged>();
    }

    [Test]
    public async Task Typing_before_a_span_changes_the_text_but_not_which_lines_are_linked()
    {
        var id = Guid.NewGuid();
        var before = CreateRecipe(new Step(id, "Whisk eggs", [new(Eggs, 6, 4)]));
        var after = CreateRecipe(new Step(id, "Gently whisk eggs", [new(Eggs, 13, 4)]));

        var changes = RecipeDiff.Compare(before, after);

        await Assert.That(changes.Single()).IsTypeOf<StepTextChanged>();
    }

    [Test]
    public async Task Linking_a_different_line_while_editing_the_text_is_both_changes()
    {
        var id = Guid.NewGuid();
        var before = CreateRecipe(new Step(id, "Whisk eggs", [new(Eggs, 6, 4)]));
        var after = CreateRecipe(new Step(id, "Whisk flour", [new(Flour, 6, 5)]));

        var changes = RecipeDiff.Compare(before, after);

        await Assert
            .That(changes.Select(c => c.GetType()))
            .IsEquivalentTo([typeof(StepTextChanged), typeof(StepLinksChanged)]);
    }

    private static Recipe CreateRecipe(Step step) =>
        new(
            Guid.NewGuid(),
            "Pancakes",
            [new IngredientGroup(Guid.Parse("00000000-0000-0000-0000-000000000002"), null, [])],
            [new StepGroup(Guid.Parse("00000000-0000-0000-0000-000000000001"), null, [step])],
            DateTimeOffset.UnixEpoch,
            DateTimeOffset.UnixEpoch,
            1
        );
}
