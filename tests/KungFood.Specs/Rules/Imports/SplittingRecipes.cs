using KungFood.Domain.Imports;

namespace KungFood.Specs.Rules.Imports;

public class SplittingRecipes
{
    private static readonly string[] Dishes =
    [
        "Lentil Soup",
        "Pear Tart",
        "Mushroom Risotto",
        "Beet Salad",
        "Oat Pancakes",
        "Fennel Gratin",
        "Plum Crumble",
        "Leek Pie",
        "Chickpea Curry",
        "Rye Bread",
        "Apple Fritters",
        "Barley Stew",
    ];

    private static string BuildRecipeText(
        string title,
        string separator = "\n",
        string? description = null
    ) =>
        string.Join(
            separator,
            [
                title,
                .. description is null ? Array.Empty<string>() : [description],
                "Ingredients",
                $"2 cups {title.ToLowerInvariant()} base",
                "1 tbsp salt",
                "3 cloves garlic, minced",
                "Method",
                "1. Mix everything together.",
                "2. Cook until done.",
            ]
        );

    private static string BuildCookbookText(int count, string join = "\n") =>
        string.Join(
            join,
            Dishes
                .Concat(Enumerable.Range(13, 60).Select(n => $"Dish Number {n}"))
                .Take(count)
                .Select(t => BuildRecipeText(t))
        );

    [Test]
    public async Task A_document_of_twelve_recipes_is_split_into_twelve_with_their_own_counts_and_previews()
    {
        var found = RecipeSplitter.FindSeveral(BuildCookbookText(12));

        await Assert.That(found.Count).IsEqualTo(12);
        await Assert.That(found.Select(f => f.Title)).IsEquivalentTo(Dishes);
        await Assert.That(found.Select(f => f.Index)).IsEquivalentTo(Enumerable.Range(0, 12));
        await Assert.That(found.All(f => f.IngredientLines == 3 && f.Steps == 2)).IsTrue();
        await Assert
            .That(found[1].Preview)
            .IsEquivalentTo(["2 cups pear tart base", "1 tbsp salt", "3 cloves garlic, minced"]);
        await Assert.That(found[1].Text).StartsWith("Pear Tart\nIngredients");
        await Assert.That(found[1].Text).DoesNotContain("Lentil");
        await Assert.That(found[1].Text).DoesNotContain("Mushroom");
    }

    [Test]
    public async Task Two_recipes_with_blank_lines_and_other_line_endings_are_split()
    {
        var text =
            $"{BuildRecipeText("Lentil Soup", "\r\n")}\r\n\r\n\r\n{BuildRecipeText("Pear Tart", "\r\n")}\r\n";

        var found = RecipeSplitter.FindSeveral(text);

        await Assert.That(found.Select(f => f.Title)).IsEquivalentTo(["Lentil Soup", "Pear Tart"]);
        await Assert.That(found[0].Steps).IsEqualTo(2);
    }

    [Test]
    public async Task A_description_between_the_title_and_the_ingredients_stays_with_its_recipe()
    {
        var text =
            BuildRecipeText("Lentil Soup", description: "A warming bowl for cold nights.")
            + "\n"
            + BuildRecipeText("Pear Tart", description: "Serves 6");

        var found = RecipeSplitter.FindSeveral(text);

        await Assert.That(found.Select(f => f.Title)).IsEquivalentTo(["Lentil Soup", "Pear Tart"]);
        await Assert.That(found[0].Text).Contains("A warming bowl for cold nights.");
        await Assert.That(found[1].Text).Contains("Serves 6");
    }

    [Test]
    public async Task One_recipe_with_group_headings_under_its_ingredients_is_not_split()
    {
        const string text =
            "Roast Chicken\nIngredients\nFor the chicken\n1 whole chicken\n2 tbsp oil\nFor the sauce\n1 cup stock\nMarinade:\n2 cloves garlic\nMethod\nSauce\n1. Roast the chicken.\n2. Simmer the sauce.";

        await Assert.That(RecipeSplitter.FindSeveral(text)).IsEmpty();
    }

    [Test]
    public async Task A_single_ingredients_heading_is_always_one_recipe_however_many_titles_it_has()
    {
        const string text =
            "Lentil Soup\nPear Tart\nIngredients\n1 cup lentils\nMethod\n1. Cook.\nBeet Salad\nOat Pancakes";

        await Assert.That(RecipeSplitter.FindSeveral(text)).IsEmpty();
    }

    [Test]
    public async Task Text_with_no_headings_or_no_text_is_not_split()
    {
        await Assert
            .That(
                RecipeSplitter.FindSeveral(
                    "Smoky Lentil Stew\nStir a cup of lentils into water.\nSimmer."
                )
            )
            .IsEmpty();
        await Assert.That(RecipeSplitter.FindSeveral("")).IsEmpty();
        await Assert.That(RecipeSplitter.FindSeveral(null)).IsEmpty();
    }

    [Test]
    public async Task Titles_in_capitals_or_with_numbering_are_found_and_the_numbering_is_dropped()
    {
        var text =
            $"{BuildRecipeText("3. LENTIL SOUP")}\n{BuildRecipeText("4) Pear Tart")}\n{BuildRecipeText("Recipe 5: Beet Salad")}\n{BuildRecipeText("## Leek Pie")}";

        var found = RecipeSplitter.FindSeveral(text);

        await Assert
            .That(found.Select(f => f.Title))
            .IsEquivalentTo(["LENTIL SOUP", "Pear Tart", "Beet Salad", "Leek Pie"]);
        await Assert.That(found[0].Text).StartsWith("LENTIL SOUP\nIngredients");
    }

    [Test]
    public async Task A_table_of_contents_in_front_is_left_out_and_does_not_break_the_split()
    {
        var text =
            "Weeknight Dinners\nContents\nLentil Soup .... 3\nPear Tart .... 7\nBeet Salad\t9\n"
            + $"{BuildRecipeText("Lentil Soup")}\n{BuildRecipeText("Pear Tart")}";

        var found = RecipeSplitter.FindSeveral(text);

        await Assert.That(found.Select(f => f.Title)).IsEquivalentTo(["Lentil Soup", "Pear Tart"]);
        await Assert.That(found[0].Text).DoesNotContain("Contents");
        await Assert.That(found[0].Text).DoesNotContain("....");
    }

    [Test]
    public async Task Recipes_separated_only_by_page_breaks_or_page_numbers_are_split()
    {
        var text =
            $"{BuildRecipeText("Lentil Soup")}\n\f\nPage 2\n{BuildRecipeText("Pear Tart")}\n12\n{BuildRecipeText("Beet Salad")}";

        var found = RecipeSplitter.FindSeveral(text);

        await Assert
            .That(found.Select(f => f.Title))
            .IsEquivalentTo(["Lentil Soup", "Pear Tart", "Beet Salad"]);
    }

    [Test]
    public async Task A_second_ingredients_heading_with_no_title_above_it_does_not_start_a_recipe()
    {
        const string text =
            "Lentil Soup\nIngredients\n1 cup lentils\nMethod\n1. Cook the lentils.\n2. Serve them.\nIngredients\n1 cup stock\nMethod\n1. Heat it.";

        await Assert.That(RecipeSplitter.FindSeveral(text)).IsEmpty();
    }

    [Test]
    public async Task Text_that_starts_with_an_ingredients_heading_and_no_title_is_not_split()
    {
        var text =
            "Ingredients\n1 cup lentils\nMethod\n1. Cook the lentils.\n"
            + BuildRecipeText("Pear Tart");

        await Assert.That(RecipeSplitter.FindSeveral(text)).IsEmpty();
    }

    [Test]
    public async Task More_than_the_limit_are_still_found_so_that_the_import_can_refuse_them()
    {
        var found = RecipeSplitter.FindSeveral(BuildCookbookText(ImportRules.MaxFoundRecipes + 1));

        await Assert.That(found.Count).IsEqualTo(ImportRules.MaxFoundRecipes + 1);
    }

    [Test]
    public async Task The_parts_together_hold_every_line_from_the_first_title_on()
    {
        var text = BuildCookbookText(4);

        var found = RecipeSplitter.FindSeveral(text);

        await Assert.That(string.Join("\n", found.Select(f => f.Text))).IsEqualTo(text);
    }

    [Test]
    public async Task A_title_that_starts_with_a_number_is_a_title_but_a_line_that_reads_as_an_ingredient_is_not()
    {
        var text =
            $"{BuildRecipeText("7 Layer Dip")}\n{BuildRecipeText("5-Minute Salsa")}\n{BuildRecipeText("2 cups of Joy")}";

        var found = RecipeSplitter.FindSeveral(text);

        await Assert
            .That(found.Select(f => f.Title))
            .IsEquivalentTo(["7 Layer Dip", "5-Minute Salsa"]);
        await Assert.That(found[1].Text).Contains("2 cups of Joy");
    }
}
