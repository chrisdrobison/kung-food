using KungFood.Domain.Imports;

namespace KungFood.RecipePages.Tests;

/// <summary>Pages that keep the structure real sites publish, with every value replaced by the lentil stew.</summary>
public class ReadingPagesShapedLikeRealSites
{
    [Test]
    [Arguments("site-101cookbooks-com")]
    [Arguments("site-bbc-co-uk")]
    [Arguments("site-bonappetit-com")]
    [Arguments("site-budgetbytes-com")]
    [Arguments("site-delish-com")]
    [Arguments("site-food-com")]
    [Arguments("site-kingarthurbaking-com")]
    [Arguments("site-marmiton-org")]
    [Arguments("site-minimalistbaker-com")]
    [Arguments("site-natashaskitchen-com")]
    [Arguments("site-pinchofyum-com")]
    [Arguments("site-recipetineats-com")]
    [Arguments("site-sallysbakingaddiction-com")]
    [Arguments("site-tasteofhome-com")]
    public async Task The_structure_a_real_site_publishes_gives_the_recipe(string page)
    {
        var recipe = RecipePageReading.Read(page);

        await Assert.That(LentilStew.JoinSharedParts(recipe)).IsEqualTo(LentilStew.Expected);
        await Assert.That(CompletenessScore.Assess(recipe!).Parts).IsEqualTo(4);
    }

    [Test]
    public async Task Tips_beside_the_steps_are_notes_and_not_steps()
    {
        var recipe = RecipePageReading.Read("site-kingarthurbaking-com");

        await Assert
            .That(recipe!.StepSections.Select(s => s.Name ?? "-"))
            .IsEquivalentTo(["Build the base", "Simmer and finish"], CollectionOrdering.Matching);
        await Assert
            .That(recipe.Notes)
            .IsEquivalentTo(
                ["Leftovers keep for three days.", "Leftovers keep for three days."],
                CollectionOrdering.Matching
            );
    }

    [Test]
    public async Task A_recipe_block_with_microdata_for_its_ingredients_and_a_class_for_its_directions_gives_both()
    {
        var recipe = RecipePageReading.Read("site-smittenkitchen-com");

        await Assert.That(recipe!.Method).IsEqualTo(ExtractionSource.Microdata);
        await Assert.That(recipe.Title).IsEqualTo(LentilStew.Title);
        await Assert
            .That(recipe.Ingredients)
            .IsEquivalentTo(LentilStew.Ingredients, CollectionOrdering.Matching);
        await Assert
            .That(recipe.Steps)
            .IsEquivalentTo(LentilStew.Steps, CollectionOrdering.Matching);
        await Assert.That(recipe.Yield).IsEqualTo("Servings: 6");
        await Assert.That(CompletenessScore.Assess(recipe).IsGoodEnough).IsTrue();
    }
}
