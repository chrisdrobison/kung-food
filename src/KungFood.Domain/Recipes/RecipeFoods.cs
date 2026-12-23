using KungFood.Domain.Foods;
using KungFood.Domain.Pantry;
using KungFood.Kitchen;

namespace KungFood.Domain.Recipes;

/// <summary>Which catalogue food each ingredient line of a recipe is about. Worked out from the line, never stored on the recipe.</summary>
public static class RecipeFoods
{
    /// <summary>The food text of a line: the line's own food when it has one, otherwise what the line parser reads from its text.</summary>
    public static string? ReadFoodText(string text, string? food) =>
        string.IsNullOrWhiteSpace(food) ? IngredientLineParser.Parse(text).Food : food;

    public static Food? Match(this FoodCatalogue catalogue, string text, string? food) =>
        catalogue.Match(ReadFoodText(text, food));

    /// <summary>The recipe with <see cref="IngredientLine.KnownFood"/> set on each line the catalogue knows.</summary>
    public static Recipe WithKnownFoods(this Recipe recipe, FoodCatalogue catalogue) =>
        recipe with
        {
            IngredientGroups =
            [
                .. recipe.IngredientGroups.Select(group =>
                    group with
                    {
                        Lines =
                        [
                            .. group.Lines.Select(line =>
                                line with
                                {
                                    KnownFood = catalogue.Match(line.Text, line.Food),
                                }
                            ),
                        ],
                    }
                ),
            ],
        };

    /// <summary>The recipe with the household's own weights among the portions of each line's known food.</summary>
    public static Recipe WithHouseholdWeights(
        this Recipe recipe,
        IReadOnlyList<HouseholdFoodWeight> weights
    ) =>
        weights.Count == 0
            ? recipe
            : recipe with
            {
                IngredientGroups =
                [
                    .. recipe.IngredientGroups.Select(group =>
                        group with
                        {
                            Lines =
                            [
                                .. group.Lines.Select(line =>
                                    line.KnownFood is { } food
                                        ? line with
                                        {
                                            KnownFood = food.WithHouseholdWeights(weights),
                                        }
                                        : line
                                ),
                            ],
                        }
                    ),
                ],
            };

    /// <summary>The lines of the recipe the catalogue knows, in recipe order, each with its food.</summary>
    public static IReadOnlyList<LineFood> MatchLines(this Recipe recipe, FoodCatalogue catalogue) =>
        MatchLines(
            recipe.IngredientGroups.SelectMany(g => g.Lines).Select(l => (l.Id, l.Text, l.Food)),
            catalogue
        );

    public static IReadOnlyList<LineFood> MatchLines(
        IEnumerable<(Guid LineId, string Text, string? Food)> lines,
        FoodCatalogue catalogue
    ) =>
        [
            .. lines
                .Select(l => (l.LineId, Known: catalogue.Match(l.Text, l.Food)))
                .Where(l => l.Known is not null)
                .Select(l => new LineFood(l.LineId, l.Known!)),
        ];

    /// <summary>Matches the lines of several recipes, giving each recipe's known lines in the order given.</summary>
    public static Dictionary<Guid, IReadOnlyList<LineFood>> MatchLinesByRecipe(
        IEnumerable<RecipeLineText> lines,
        FoodCatalogue catalogue
    ) =>
        lines
            .GroupBy(l => l.RecipeId)
            .ToDictionary(
                g => g.Key,
                g => MatchLines(g.Select(l => (l.LineId, l.Text, l.Food)), catalogue)
            );

    /// <summary>How many lines of each recipe have text, a food the catalogue does not know and no own item on hand for it.</summary>
    public static Dictionary<Guid, int> CountUnrecognisedLines(
        IEnumerable<RecipeLineText> lines,
        FoodCatalogue catalogue,
        IReadOnlySet<string>? ownOnHand = null
    ) =>
        lines
            .GroupBy(l => l.RecipeId)
            .ToDictionary(
                g => g.Key,
                g =>
                    g.Count(l =>
                        !string.IsNullOrWhiteSpace(l.Text)
                        && catalogue.Match(l.Text, l.Food) is null
                        && !(
                            ownOnHand is not null
                            && PantryRules.IsCoveredByOwnItem(l.Text, l.Food, ownOnHand)
                        )
                    )
            );
}
