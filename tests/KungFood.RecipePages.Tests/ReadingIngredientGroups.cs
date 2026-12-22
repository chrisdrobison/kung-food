using KungFood.Domain.Imports;

namespace KungFood.RecipePages.Tests;

public class ReadingIngredientGroups
{
    private static readonly string[] WprmLines =
    [
        "1½ cups brown lentils (rinsed)",
        "2 tablespoons olive oil",
        "1 large onion (finely diced)",
        "3 cloves garlic (minced)",
        "1 teaspoon smoked paprika",
        "1 can crushed tomatoes ((14 oz))",
        "4 cups vegetable stock",
        "Salt & freshly ground pepper (to taste)",
    ];

    private static string DescribeGroups(ExtractedRecipe? recipe) =>
        string.Join(
            " | ",
            recipe!.IngredientGroups.Select(group =>
                $"{group.Name ?? "-"}: {string.Join(" / ", group.Lines)}"
            )
        );

    private static string BuildPage(string[] structured, string body, string? microdata = null) =>
        $$"""
        <html><head><script type="application/ld+json">
        {"@type": "Recipe", "name": "Toast", "recipeIngredient": [{{string.Join(
            ", ",
            structured.Select(line => $"\"{line}\"")
        )}}]}
        </script></head><body>{{microdata}}{{body}}</body></html>
        """;

    private static string BuildWprmContainer(params (string? Name, string[] Lines)[] groups) =>
        "<div class=\"wprm-recipe-ingredients-container\">"
        + string.Concat(
            groups.Select(group =>
                "<div class=\"wprm-recipe-ingredient-group\">"
                + (
                    group.Name is null
                        ? ""
                        : $"<h4 class=\"wprm-recipe-group-name\">{group.Name}</h4>"
                )
                + "<ul class=\"wprm-recipe-ingredients\">"
                + string.Concat(
                    group.Lines.Select(line =>
                        $"<li class=\"wprm-recipe-ingredient\"><span class=\"wprm-recipe-ingredient-name\">{line}</span></li>"
                    )
                )
                + "</ul></div>"
            )
        )
        + "</div>";

    private static string ReadGroupedShape(
        string[] structured,
        string body,
        string? microdata = null
    ) => DescribeGroups(RecipePageReading.ReadHtml(BuildPage(structured, body, microdata)));

    [Test]
    public async Task A_WP_Recipe_Maker_page_gets_its_groups_in_the_page_order()
    {
        var recipe = RecipePageReading.Read("lentil-stew-wprm");

        await Assert
            .That(recipe!.IngredientGroups.Select(group => group.Name ?? "-"))
            .IsEquivalentTo(["The lentils", "The base", "The broth"], CollectionOrdering.Matching);
        await Assert
            .That(recipe.IngredientGroups.Select(group => group.Lines.Count))
            .IsEquivalentTo([1, 4, 3], CollectionOrdering.Matching);
        await Assert
            .That(recipe.IngredientGroups.SelectMany(group => group.Lines))
            .IsEquivalentTo(WprmLines, CollectionOrdering.Matching);
        await Assert
            .That(recipe.Ingredients)
            .IsEquivalentTo(WprmLines, CollectionOrdering.Matching);
        await Assert.That(recipe.Method).IsEqualTo(ExtractionSource.JsonLd);
    }

    [Test]
    public async Task A_Tasty_Recipes_page_gets_its_groups_and_the_rest_of_the_recipe_is_unchanged()
    {
        var recipe = RecipePageReading.Read("lentil-stew-tasty");

        await Assert
            .That(recipe!.IngredientGroups.Select(group => group.Name ?? "-"))
            .IsEquivalentTo(["For the stew", "To finish"], CollectionOrdering.Matching);
        await Assert
            .That(recipe.IngredientGroups.Select(group => group.Lines.Count))
            .IsEquivalentTo([5, 3], CollectionOrdering.Matching);
        await Assert.That(LentilStew.JoinSharedParts(recipe)).IsEqualTo(LentilStew.Expected);
    }

    [Test]
    public async Task A_page_without_a_recipe_plugin_has_one_unnamed_group_of_every_line()
    {
        var recipe = RecipePageReading.Read("lentil-stew");

        await Assert.That(recipe!.IngredientGroups.Count).IsEqualTo(1);
        await Assert.That(recipe.IngredientGroups[0].Name).IsNull();
        await Assert
            .That(recipe.IngredientGroups[0].Lines)
            .IsEquivalentTo(LentilStew.Ingredients, CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_page_line_the_structured_data_lacks_keeps_every_structured_line_in_one_group()
    {
        var shape = ReadGroupedShape(
            ["a", "b", "c"],
            BuildWprmContainer(("One", ["a", "b"]), ("Two", ["c", "extra"]))
        );

        await Assert.That(shape).IsEqualTo("-: a / b / c");
    }

    [Test]
    public async Task A_structured_line_the_page_lacks_keeps_every_structured_line_in_one_group()
    {
        var shape = ReadGroupedShape(
            ["a", "b", "c", "d"],
            BuildWprmContainer(("One", ["a", "b"]), ("Two", ["c"]))
        );

        await Assert.That(shape).IsEqualTo("-: a / b / c / d");
    }

    [Test]
    public async Task Lines_in_another_order_keep_every_structured_line_in_one_group()
    {
        var shape = ReadGroupedShape(
            ["a", "b", "c"],
            BuildWprmContainer(("One", ["b", "a"]), ("Two", ["c"]))
        );

        await Assert.That(shape).IsEqualTo("-: a / b / c");
    }

    [Test]
    public async Task A_page_line_whose_text_differs_keeps_the_structured_lines_in_one_group()
    {
        var shape = ReadGroupedShape(
            ["a", "b", "c"],
            BuildWprmContainer(("One", ["a", "b"]), ("Two", ["see"]))
        );

        await Assert.That(shape).IsEqualTo("-: a / b / c");
    }

    [Test]
    public async Task A_single_group_without_a_heading_is_the_one_unnamed_group()
    {
        var shape = ReadGroupedShape(["a", "b"], BuildWprmContainer((null, ["a", "b"])));

        await Assert.That(shape).IsEqualTo("-: a / b");
    }

    [Test]
    public async Task A_single_group_with_a_heading_keeps_the_heading()
    {
        var shape = ReadGroupedShape(["a", "b"], BuildWprmContainer(("The lot", ["a", "b"])));

        await Assert.That(shape).IsEqualTo("The lot: a / b");
    }

    [Test]
    public async Task Identical_lines_in_two_groups_are_assigned_in_order()
    {
        var shape = ReadGroupedShape(
            ["1 cup water", "salt", "1 cup water"],
            BuildWprmContainer(("Broth", ["1 cup water", "salt"]), ("Sauce", ["1 cup water"]))
        );

        await Assert.That(shape).IsEqualTo("Broth: 1 cup water / salt | Sauce: 1 cup water");
    }

    [Test]
    public async Task Case_and_spacing_do_not_matter_when_matching_and_the_structured_text_is_kept()
    {
        var shape = ReadGroupedShape(
            ["1 cup Water", "2 Eggs"],
            BuildWprmContainer(("One", ["1   CUP\n water"]), ("Two", ["2 eggs"]))
        );

        await Assert.That(shape).IsEqualTo("One: 1 cup Water | Two: 2 Eggs");
    }

    [Test]
    public async Task Entities_in_the_page_are_decoded_before_matching()
    {
        var shape = ReadGroupedShape(
            ["salt & pepper", "oil"],
            BuildWprmContainer(("Season", ["salt &amp; pepper"]), ("Fat", ["oil"]))
        );

        await Assert.That(shape).IsEqualTo("Season: salt & pepper | Fat: oil");
    }

    [Test]
    [Arguments("1 tbsp oil (extra virgin)")]
    [Arguments("1 tbsp oil extra virgin")]
    public async Task WP_Recipe_Maker_notes_match_whether_the_JSON_LD_wraps_them_in_parentheses_or_not(
        string structured
    )
    {
        var shape = ReadGroupedShape(
            [structured, "salt"],
            """
            <div class="wprm-recipe-ingredients-container">
              <div class="wprm-recipe-ingredient-group"><h4 class="wprm-recipe-group-name">Fat</h4><ul>
                <li class="wprm-recipe-ingredient"><span class="wprm-recipe-ingredient-amount">1</span> <span class="wprm-recipe-ingredient-unit">tbsp</span> <span class="wprm-recipe-ingredient-name">oil</span> <span class="wprm-recipe-ingredient-notes">extra virgin</span></li></ul></div>
              <div class="wprm-recipe-ingredient-group"><h4 class="wprm-recipe-group-name">Season</h4><ul>
                <li class="wprm-recipe-ingredient"><span class="wprm-recipe-ingredient-name">salt</span></li></ul></div>
            </div>
            """
        );

        await Assert.That(shape).IsEqualTo($"Fat: {structured} | Season: salt");
    }

    [Test]
    public async Task An_en_dash_on_the_page_matches_a_hyphen_in_the_structured_line_and_the_hyphen_is_kept()
    {
        var shape = ReadGroupedShape(
            ["2-3 tbsp oil", "salt"],
            BuildWprmContainer(("Fat", ["2–3 tbsp oil"]), ("Season", ["salt"]))
        );

        await Assert.That(shape).IsEqualTo("Fat: 2-3 tbsp oil | Season: salt");
    }

    [Test]
    public async Task A_heading_with_markup_is_plain_text_trimmed_and_without_its_colon()
    {
        var shape = ReadGroupedShape(
            ["a", "b", "c"],
            BuildWprmContainer(
                ("  For the <b>sauce</b> <img src=\"x\" onerror=\"alert(1)\">: ", ["a"]),
                ("<img src=\"x\">", ["b"]),
                (":", ["c"])
            )
        );

        await Assert.That(shape).IsEqualTo("For the sauce: a | -: b | -: c");
    }

    [Test]
    public async Task The_container_whose_lines_match_is_the_one_used()
    {
        var shape = ReadGroupedShape(
            ["a", "b"],
            BuildWprmContainer(("Related", ["x", "y"]))
                + BuildWprmContainer(("One", ["a"]), ("Two", ["b"]))
        );

        await Assert.That(shape).IsEqualTo("One: a | Two: b");
    }

    [Test]
    public async Task When_no_container_matches_the_structured_lines_stay_in_one_group()
    {
        var shape = ReadGroupedShape(
            ["a", "b"],
            BuildWprmContainer(("Related", ["x", "y"]))
                + BuildWprmContainer(("Other", ["a"]), ("Another", ["z"]))
        );

        await Assert.That(shape).IsEqualTo("-: a / b");
    }

    [Test]
    public async Task Microdata_ingredients_are_grouped_by_a_plugin_container_too()
    {
        var recipe = RecipePageReading.ReadHtml(
            """
            <div itemscope itemtype="https://schema.org/Recipe">
              <span itemprop="name">Toast</span>
              <span itemprop="recipeIngredient">bread</span>
              <span itemprop="recipeIngredient">butter</span>
              <span itemprop="recipeIngredient">jam</span>
            </div>
            <div class="wprm-recipe-ingredients-container">
              <div class="wprm-recipe-ingredient-group"><h4 class="wprm-recipe-group-name">Base</h4><ul>
                <li class="wprm-recipe-ingredient"><span class="wprm-recipe-ingredient-name">bread</span></li></ul></div>
              <div class="wprm-recipe-ingredient-group"><h4 class="wprm-recipe-group-name">Spread</h4><ul>
                <li class="wprm-recipe-ingredient"><span class="wprm-recipe-ingredient-name">butter</span></li>
                <li class="wprm-recipe-ingredient"><span class="wprm-recipe-ingredient-name">jam</span></li></ul></div>
            </div>
            """
        );

        await Assert.That(recipe!.Method).IsEqualTo(ExtractionSource.Microdata);
        await Assert.That(DescribeGroups(recipe)).IsEqualTo("Base: bread | Spread: butter / jam");
    }

    [Test]
    public async Task A_Tasty_list_without_a_heading_before_it_is_an_unnamed_group()
    {
        var shape = ReadGroupedShape(
            ["a", "b"],
            """
            <div class="tasty-recipes-ingredients"><div data-tasty-recipes-customization="x">
              <ul><li>a</li></ul>
              <p><strong>Then</strong></p>
              <ul><li>b</li></ul>
            </div></div>
            """
        );

        await Assert.That(shape).IsEqualTo("-: a | Then: b");
    }

    [Test]
    public async Task A_paragraph_that_is_not_only_bold_text_is_not_a_heading()
    {
        var shape = ReadGroupedShape(
            ["a", "b"],
            """
            <div class="tasty-recipes-ingredients"><div data-tasty-recipes-customization="x">
              <p>Use <strong>good</strong> oil</p>
              <ul><li>a</li></ul>
              <p><strong>Then</strong></p>
              <ul><li>b</li></ul>
            </div></div>
            """
        );

        await Assert.That(shape).IsEqualTo("-: a | Then: b");
    }

    [Test]
    public async Task Plain_lists_under_bold_paragraphs_are_grouped_without_a_recipe_plugin()
    {
        var shape = ReadGroupedShape(
            ["a", "b", "c"],
            """
            <ul><li>Home</li><li>Recipes</li></ul>
            <article>
              <p><strong>Note:</strong> A riff on toast.</p>
              <p>&zwj;<strong>Ground pork:</strong> </p>
              <ul><li>a</li><li>b</li></ul>
              <p>&zwj;<strong>Soup base:</strong> </p>
              <ul><li>c</li></ul>
            </article>
            <article><p><strong>For the pork:</strong></p><ol><li>Fry.</li></ol></article>
            """
        );

        await Assert.That(shape).IsEqualTo("Ground pork: a / b | Soup base: c");
    }

    [Test]
    public async Task Plain_lists_that_differ_from_the_structured_lines_keep_them_in_one_group()
    {
        var shape = ReadGroupedShape(
            ["a", "b"],
            """
            <p><strong>One</strong></p><ul><li>a</li></ul>
            <p><strong>Two</strong></p><ul><li>b</li><li>extra</li></ul>
            """
        );

        await Assert.That(shape).IsEqualTo("-: a / b");
    }
}
