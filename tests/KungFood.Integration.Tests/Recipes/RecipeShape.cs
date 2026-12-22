using KungFood.Domain.Recipes;

namespace KungFood.Integration.Tests.Recipes;

/// <summary>A recipe reduced to what a read must keep, so two reads compare by content and not by list instances.</summary>
internal static class RecipeShape
{
    public static string DescribeRecipeContent(Recipe recipe) =>
        string.Join(
            "|",
            recipe.Id,
            recipe.Title,
            recipe.Version,
            string.Join(
                ";",
                recipe.IngredientGroups.Select(g =>
                    $"{g.Id}:{g.Name}:{string.Join(",", g.Lines.Select(l => $"{l.Id} {l.Text}"))}"
                )
            ),
            string.Join(
                ";",
                recipe.StepGroups.Select(g =>
                    $"{g.Id}:{g.Name}:{string.Join(",", g.Steps.Select(s => $"{s.Id} {s.Text}"))}"
                )
            )
        );
}
