using KungFood.Domain.Imports;

namespace KungFood.RecipePages.Tests;

/// <summary>The recipe every saved lentil stew page publishes, in the page's words.</summary>
internal static class LentilStew
{
    public const string Title = "Smoky Lentil & Tomato Stew";
    public const string ImageUrl = "https://example.com/images/lentil-stew.jpg";
    public const string Author = "Marta Holloway";

    public static readonly string[] Ingredients =
    [
        "1½ cups (300 g) brown lentils, rinsed",
        "2 tablespoons olive oil",
        "1 large onion, finely diced",
        "3 cloves garlic, minced",
        "1 teaspoon smoked paprika",
        "1 can (14 oz) crushed tomatoes",
        "4 cups vegetable stock",
        "Salt & freshly ground pepper, to taste",
    ];

    public static readonly string[] Steps =
    [
        "Warm the olive oil in a large pot over medium heat.",
        "Cook the onion for 8 minutes, then add the garlic and paprika and stir for 1 minute.",
        "Add the lentils, tomatoes and stock. Bring to a boil, then simmer for 35 minutes.",
        "Season with salt & pepper and serve hot.",
    ];

    /// <summary>The parts every page agrees on, joined so a difference of one word or one place in the order shows.</summary>
    public static string JoinSharedParts(ExtractedRecipe? recipe) =>
        recipe is null
            ? "nothing"
            : string.Join(
                "\n",
                [
                    $"title: {recipe.Title}",
                    $"image: {recipe.ImageUrl}",
                    $"author: {recipe.Author}",
                    .. recipe.Ingredients.Select((line, i) => $"ingredient {i + 1}: {line}"),
                    .. recipe.Steps.Select((step, i) => $"step {i + 1}: {step}"),
                ]
            );

    public static readonly string Expected = JoinSharedParts(
        new ExtractedRecipe
        {
            Title = Title,
            ImageUrl = ImageUrl,
            Author = Author,
            Ingredients = Ingredients,
            StepSections = [new(null, Steps)],
            Method = ExtractionSource.JsonLd,
        }
    );
}
