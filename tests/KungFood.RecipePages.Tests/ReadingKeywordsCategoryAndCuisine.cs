namespace KungFood.RecipePages.Tests;

public class ReadingKeywordsCategoryAndCuisine
{
    private static string BuildRecipeJson(string members) => $$"""
        {"@type":"Recipe","name":"Smoky Lentil Stew","recipeIngredient":["1 cup lentils"],{{members}}"recipeInstructions":"Cook."}
        """;

    [Test]
    public async Task Keywords_written_as_one_comma_separated_string_come_back_as_given()
    {
        var recipe = RecipePageReading.ReadJsonLd(
            BuildRecipeJson("\"keywords\":\"weeknight, one pot,vegan\",")
        );

        await Assert.That(string.Join("|", recipe!.Keywords)).IsEqualTo("weeknight, one pot,vegan");
    }

    [Test]
    public async Task Keywords_written_as_an_array_come_back_one_each()
    {
        var recipe = RecipePageReading.ReadJsonLd(
            BuildRecipeJson("\"keywords\":[\"weeknight\",\"one pot\"],")
        );

        await Assert.That(string.Join("|", recipe!.Keywords)).IsEqualTo("weeknight|one pot");
    }

    [Test]
    public async Task Category_and_cuisine_come_back_as_a_string_or_as_an_array()
    {
        var recipe = RecipePageReading.ReadJsonLd(
            BuildRecipeJson(
                "\"recipeCategory\":[\"Dinner\",\"Soup\"],\"recipeCuisine\":\"Indian\","
            )
        );

        await Assert.That(string.Join("|", recipe!.Categories)).IsEqualTo("Dinner|Soup");
        await Assert.That(string.Join("|", recipe.Cuisines)).IsEqualTo("Indian");
    }

    [Test]
    public async Task A_named_object_gives_its_name_and_markup_is_cleaned()
    {
        var recipe = RecipePageReading.ReadJsonLd(
            BuildRecipeJson(
                "\"recipeCategory\":{\"@type\":\"Thing\",\"name\":\"Main &amp; Side\"},"
            )
        );

        await Assert.That(string.Join("|", recipe!.Categories)).IsEqualTo("Main & Side");
    }

    [Test]
    public async Task A_page_with_none_gives_none()
    {
        var recipe = RecipePageReading.ReadJsonLd(BuildRecipeJson(""));

        await Assert.That(recipe!.Keywords).IsEmpty();
        await Assert.That(recipe.Categories).IsEmpty();
        await Assert.That(recipe.Cuisines).IsEmpty();
    }

    [Test]
    public async Task Microdata_gives_keywords_category_and_cuisine()
    {
        var recipe = RecipePageReading.ReadHtml(
            """
            <div itemscope itemtype="http://schema.org/Recipe">
              <h1 itemprop="name">Smoky Lentil Stew</h1>
              <meta itemprop="keywords" content="weeknight, one pot">
              <span itemprop="recipeCategory">Dinner</span>
              <span itemprop="recipeCuisine">Indian</span>
            </div>
            """
        );

        await Assert.That(string.Join("|", recipe!.Keywords)).IsEqualTo("weeknight, one pot");
        await Assert.That(string.Join("|", recipe.Categories)).IsEqualTo("Dinner");
        await Assert.That(string.Join("|", recipe.Cuisines)).IsEqualTo("Indian");
    }
}
