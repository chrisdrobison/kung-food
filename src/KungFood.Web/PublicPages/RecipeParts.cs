using KungFood.Domain.Recipes;
using KungFood.Kitchen;

namespace KungFood.Web.PublicPages;

/// <summary>What a recipe page and a print page both show of a recipe, as the recipe wrote it: no amount is worked out.</summary>
internal static class RecipeParts
{
    public static string? Yield(Recipe recipe) =>
        RecipeScaling.YieldText(recipe.Yield, Rational.One);

    private static string YieldLabel(Recipe recipe) =>
        string.IsNullOrWhiteSpace(recipe.Yield?.Unit) ? "Servings" : "Yield";

    public static int? Total(Recipe recipe) =>
        recipe.TotalMinutes
        ?? (recipe.PrepMinutes is { } prep && recipe.CookMinutes is { } cook ? prep + cook : null);

    public static List<FactView> Facts(Recipe recipe)
    {
        var facts = new List<FactView>();
        if (!string.IsNullOrWhiteSpace(Yield(recipe)))
            facts.Add(new FactView(YieldLabel(recipe), Yield(recipe)!));
        if (recipe.PrepMinutes is > 0 and var prepMinutes)
            facts.Add(new FactView("Prep", PublicPageText.Minutes(prepMinutes)));
        if (recipe.CookMinutes is > 0 and var cookMinutes)
            facts.Add(new FactView("Cook", PublicPageText.Minutes(cookMinutes)));
        if (Total(recipe) is > 0 and var totalMinutes)
            facts.Add(new FactView("Total", PublicPageText.Minutes(totalMinutes)));
        return facts;
    }

    public static IReadOnlyList<RecipeGroupView> Ingredients(Recipe recipe) =>
        [
            .. recipe
                .IngredientGroups.Where(g => g.Lines.Count > 0)
                .Select(g => new RecipeGroupView(g.Name, [.. g.Lines.Select(l => l.Text)])),
        ];

    public static IReadOnlyList<RecipeGroupView> Steps(Recipe recipe) =>
        [
            .. recipe
                .StepGroups.Where(g => g.Steps.Count > 0)
                .Select(g => new RecipeGroupView(g.Name, [.. g.Steps.Select(s => s.Text)])),
        ];

    /// <summary>The address the recipe came from, only when it is http or https.</summary>
    public static Uri? Source(Recipe recipe) =>
        recipe.Provenance?.SourceUrl is { Scheme: "http" or "https" } url ? url : null;
}
