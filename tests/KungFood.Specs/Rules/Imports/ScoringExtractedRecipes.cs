using KungFood.Domain.Imports;

namespace KungFood.Specs.Rules.Imports;

public class ScoringExtractedRecipes
{
    private static ExtractedRecipe CreateRecipe(
        string? title = "Toast",
        int ingredients = 2,
        int steps = 1,
        string? image = "https://example.com/toast.jpg"
    ) =>
        new()
        {
            Title = title,
            Ingredients = [.. Enumerable.Range(1, ingredients).Select(i => $"ingredient {i}")],
            StepSections =
                steps == 0
                    ? []
                    : [new(null, [.. Enumerable.Range(1, steps).Select(i => $"step {i}")])],
            ImageUrl = image,
            Method = ExtractionSource.JsonLd,
        };

    [Test]
    public async Task A_recipe_with_a_name_two_ingredients_a_step_and_an_image_has_every_part()
    {
        var score = CompletenessScore.Assess(CreateRecipe());

        await Assert.That(score.Parts).IsEqualTo(4);
        await Assert.That(score.IsGoodEnough).IsTrue();
    }

    [Test]
    public async Task A_missing_image_lowers_the_score_but_the_recipe_is_still_good_enough()
    {
        var score = CompletenessScore.Assess(CreateRecipe(image: null));

        await Assert.That(score.HasImage).IsFalse();
        await Assert.That(score.Parts).IsEqualTo(3);
        await Assert.That(score.IsGoodEnough).IsTrue();
    }

    [Test]
    public async Task One_ingredient_is_not_enough()
    {
        var score = CompletenessScore.Assess(CreateRecipe(ingredients: 1));

        await Assert.That(score.HasIngredients).IsFalse();
        await Assert.That(score.IsGoodEnough).IsFalse();
    }

    [Test]
    public async Task A_recipe_without_steps_is_not_good_enough()
    {
        var score = CompletenessScore.Assess(CreateRecipe(steps: 0));

        await Assert.That(score.HasSteps).IsFalse();
        await Assert.That(score.IsGoodEnough).IsFalse();
    }

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments("   ")]
    public async Task A_recipe_without_a_name_is_not_good_enough(string? title)
    {
        var score = CompletenessScore.Assess(CreateRecipe(title: title));

        await Assert.That(score.HasName).IsFalse();
        await Assert.That(score.IsGoodEnough).IsFalse();
    }

    [Test]
    public async Task A_recipe_with_nothing_scores_zero()
    {
        var score = CompletenessScore.Assess(
            CreateRecipe(title: null, ingredients: 0, steps: 0, image: null)
        );

        await Assert.That(score.Parts).IsEqualTo(0);
    }

    [Test]
    public async Task Steps_in_several_sections_count_together()
    {
        var recipe = CreateRecipe(steps: 0) with
        {
            StepSections = [new("Mix", []), new("Bake", ["Bake."])],
        };

        await Assert.That(CompletenessScore.Assess(recipe).HasSteps).IsTrue();
    }
}
