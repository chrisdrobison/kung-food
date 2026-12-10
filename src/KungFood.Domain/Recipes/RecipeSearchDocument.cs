namespace KungFood.Domain.Recipes;

/// <summary>
/// The plain text a recipe is searched by, in the three weights the search gives it: the title,
/// the ingredient lines one to a line, and the notes then the steps one to a line.
/// </summary>
public sealed record RecipeSearchDocument(string Title, string Ingredients, string Body)
{
    /// <summary>The title and the ingredient lines, which is what a misspelling is matched against.</summary>
    public string Text => Title + "\n" + Ingredients;

    public static RecipeSearchDocument From(Recipe recipe) =>
        new(
            recipe.Title,
            string.Join('\n', recipe.IngredientGroups.SelectMany(g => g.Lines).Select(l => l.Text)),
            string.Join(
                '\n',
                recipe.Notes.Concat(recipe.StepGroups.SelectMany(g => g.Steps).Select(s => s.Text))
            )
        );
}
