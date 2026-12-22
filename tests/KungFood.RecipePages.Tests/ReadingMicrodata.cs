using KungFood.Domain.Imports;

namespace KungFood.RecipePages.Tests;

public class ReadingMicrodata
{
    [Test]
    [Arguments("lentil-stew-microdata")]
    [Arguments("lentil-stew-microdata-sections")]
    public async Task A_page_with_microdata_and_no_JSON_LD_gives_the_recipe(string page)
    {
        var recipe = RecipePageReading.Read(page);

        await Assert.That(recipe).IsNotNull();
        await Assert.That(recipe!.Method).IsEqualTo(ExtractionSource.Microdata);
        await Assert
            .That(LentilStew.JoinSharedParts(recipe with { Method = ExtractionSource.JsonLd }))
            .IsEqualTo(LentilStew.Expected);
    }

    [Test]
    public async Task The_values_of_each_kind_of_element_are_read_by_the_microdata_rules()
    {
        var recipe = RecipePageReading.Read("lentil-stew-microdata");

        await Assert.That(recipe!.ImageUrl).IsEqualTo(LentilStew.ImageUrl);
        await Assert.That(recipe.PrepTime).IsEqualTo(TimeSpan.FromMinutes(15));
        await Assert.That(recipe.CookTime).IsEqualTo(TimeSpan.FromMinutes(40));
        await Assert.That(recipe.TotalTime).IsEqualTo(TimeSpan.FromMinutes(55));
        await Assert.That(recipe.Yield).IsEqualTo("6 servings");
        await Assert
            .That(recipe.Description)
            .IsEqualTo("A pantry stew that tastes better the next day.");
        await Assert
            .That(recipe.SourceUrl)
            .IsEqualTo("https://example.com/recipes/smoky-lentil-stew");
    }

    [Test]
    public async Task Sections_of_steps_in_microdata_keep_their_names()
    {
        var recipe = RecipePageReading.Read("lentil-stew-microdata-sections");

        await Assert
            .That(recipe!.StepSections.Select(s => s.Name ?? "-"))
            .IsEquivalentTo(["Build the base", "Simmer and finish"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Properties_of_a_nested_item_are_not_the_recipes_own()
    {
        var recipe = RecipePageReading.ReadHtml(
            """
            <div itemscope itemtype="https://schema.org/Recipe">
              <span itemprop="name">Toast</span>
              <div itemprop="nutrition" itemscope itemtype="https://schema.org/NutritionInformation">
                <span itemprop="name">Not the title</span>
                <span itemprop="recipeIngredient">Not an ingredient</span>
              </div>
              <span itemprop="recipeIngredient">bread</span>
            </div>
            """
        );

        await Assert.That(recipe!.Title).IsEqualTo("Toast");
        await Assert
            .That(recipe.Ingredients)
            .IsEquivalentTo(["bread"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Instructions_in_one_element_with_line_breaks_are_separate_steps()
    {
        var recipe = RecipePageReading.ReadHtml(
            """
            <div itemscope itemtype="http://schema.org/Recipe">
              <h1 itemprop="name">Toast</h1>
              <div itemprop="recipeInstructions"><p>Slice the bread.</p><p>Toast it.<br>Butter it.</p></div>
            </div>
            """
        );

        await Assert
            .That(recipe!.Steps)
            .IsEquivalentTo(
                ["Slice the bread.", "Toast it.", "Butter it."],
                CollectionOrdering.Matching
            );
    }

    [Test]
    public async Task JSON_LD_is_used_when_the_page_has_both()
    {
        var recipe = RecipePageReading.ReadHtml(
            """
            <script type="application/ld+json">{"@type":"Recipe","name":"From JSON-LD","recipeIngredient":["a"]}</script>
            <div itemscope itemtype="http://schema.org/Recipe"><h1 itemprop="name">From microdata</h1></div>
            """
        );

        await Assert.That(recipe!.Title).IsEqualTo("From JSON-LD");
        await Assert.That(recipe.Method).IsEqualTo(ExtractionSource.JsonLd);
    }

    [Test]
    public async Task Microdata_is_used_when_the_JSON_LD_holds_no_recipe()
    {
        var recipe = RecipePageReading.ReadHtml(
            """
            <script type="application/ld+json">{"@type":"WebPage"}</script>
            <div itemscope itemtype="http://schema.org/Recipe"><h1 itemprop="name">From microdata</h1></div>
            """
        );

        await Assert.That(recipe!.Title).IsEqualTo("From microdata");
        await Assert.That(recipe.Method).IsEqualTo(ExtractionSource.Microdata);
    }
}
