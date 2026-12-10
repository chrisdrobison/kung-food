namespace KungFood.Domain.Recipes;

/// <summary>
/// The plain text a recipe is searched by, in the weights the search gives it: the title, the ingredient lines one to a line,
/// the tags one to a line (weighted with the ingredient lines), and the notes then the steps one to a line.
/// </summary>
public sealed record RecipeSearchDocument(
    string Title,
    string Ingredients,
    string Body,
    string Tags = ""
)
{
    /// <summary>The title, the ingredient lines and the tags, which is what a misspelling is matched against.</summary>
    public string Text =>
        Tags.Length == 0 ? Title + "\n" + Ingredients : Title + "\n" + Ingredients + "\n" + Tags;

    public static RecipeSearchDocument From(Recipe recipe) =>
        new(
            recipe.Title,
            string.Join('\n', recipe.IngredientGroups.SelectMany(g => g.Lines).Select(l => l.Text)),
            string.Join(
                '\n',
                recipe.Notes.Concat(recipe.StepGroups.SelectMany(g => g.Steps).Select(s => s.Text))
            ),
            string.Join('\n', recipe.Tags)
        );
}
