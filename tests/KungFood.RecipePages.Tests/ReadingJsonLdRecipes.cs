using KungFood.Domain.Imports;

namespace KungFood.RecipePages.Tests;

public class ReadingJsonLdRecipes
{
    [Test]
    public async Task A_page_with_a_recipe_in_JSON_LD_gives_the_title_ingredients_steps_and_image_as_the_page_has_them()
    {
        var recipe = RecipePageReading.Read("lentil-stew");

        await Assert.That(recipe).IsNotNull();
        await Assert.That(recipe!.Title).IsEqualTo(LentilStew.Title);
        await Assert.That(LentilStew.JoinSharedParts(recipe)).IsEqualTo(LentilStew.Expected);
        await Assert.That(recipe.Method).IsEqualTo(ExtractionSource.JsonLd);
    }

    [Test]
    public async Task A_line_with_no_word_or_number_is_still_an_ingredient_kept_as_written_after_the_others()
    {
        var recipe = RecipePageReading.Read("lentil-stew-unreadable-line");

        await Assert
            .That(recipe!.Ingredients)
            .IsEquivalentTo([.. LentilStew.Ingredients, "~~ ??? ~~"]);
        await Assert.That(recipe.Ingredients[^1]).IsEqualTo("~~ ??? ~~");
    }

    [Test]
    public async Task Steps_outside_any_section_form_one_unnamed_section()
    {
        var recipe = RecipePageReading.Read("lentil-stew");

        await Assert.That(recipe!.StepSections.Count).IsEqualTo(1);
        await Assert.That(recipe.StepSections[0].Name).IsNull();
    }

    [Test]
    public async Task The_yield_times_description_and_source_come_back_too()
    {
        var recipe = RecipePageReading.Read("lentil-stew");

        await Assert.That(recipe!.Yield).IsEqualTo("6 servings");
        await Assert.That(recipe.PrepTime).IsEqualTo(TimeSpan.FromMinutes(15));
        await Assert.That(recipe.CookTime).IsEqualTo(TimeSpan.FromMinutes(40));
        await Assert.That(recipe.TotalTime).IsEqualTo(TimeSpan.FromMinutes(55));
        await Assert
            .That(recipe.Description)
            .IsEqualTo("A pantry stew that tastes better the next day.");
        await Assert
            .That(recipe.SourceUrl)
            .IsEqualTo("https://example.com/recipes/smoky-lentil-stew");
    }

    [Test]
    public async Task The_address_the_page_was_read_from_is_the_source_when_the_page_names_none()
    {
        var recipe = RecipePageReading.Read("lentil-stew-type-array");

        await Assert.That(recipe!.SourceUrl).IsEqualTo(RecipePageReading.Url.ToString());
    }
}
