using KungFood.Domain.Recipes;
using KungFood.Kitchen;

namespace KungFood.Web.PublicPages;

/// <summary>What a recipe page and a print page both show of a recipe, as the recipe wrote it: no amount is worked out.</summary>
internal static class RecipeParts
{
    public static string? FormatYield(Recipe recipe) =>
        RecipeScaling.FormatYield(recipe.Yield, Rational.One);

    private static string GetYieldLabel(Recipe recipe) =>
        string.IsNullOrWhiteSpace(recipe.Yield?.Unit) ? "Servings" : "Yield";

    public static int? CalculateTotalMinutes(Recipe recipe) =>
        recipe.TotalMinutes
        ?? (recipe.PrepMinutes is { } prep && recipe.CookMinutes is { } cook ? prep + cook : null);

    public static List<FactView> BuildFacts(Recipe recipe)
    {
        var facts = new List<FactView>();
        if (!string.IsNullOrWhiteSpace(FormatYield(recipe)))
            facts.Add(new FactView(GetYieldLabel(recipe), FormatYield(recipe)!));
        if (recipe.PrepMinutes is > 0 and var prepMinutes)
            facts.Add(new FactView("Prep", PublicPageText.FormatMinutes(prepMinutes)));
        if (recipe.CookMinutes is > 0 and var cookMinutes)
            facts.Add(new FactView("Cook", PublicPageText.FormatMinutes(cookMinutes)));
        if (CalculateTotalMinutes(recipe) is > 0 and var totalMinutes)
            facts.Add(new FactView("Total", PublicPageText.FormatMinutes(totalMinutes)));
        return facts;
    }

    public static IReadOnlyList<RecipeGroupView> BuildIngredientSections(Recipe recipe) =>
        [
            .. recipe
                .IngredientGroups.Where(g => g.Lines.Count > 0)
                .Select(g => new RecipeGroupView(g.Name, [.. g.Lines.Select(l => l.Text)])),
        ];

    public static IReadOnlyList<RecipeGroupView> BuildStepSections(Recipe recipe) =>
        [
            .. recipe
                .StepGroups.Where(g => g.Steps.Count > 0)
                .Select(g => new RecipeGroupView(g.Name, [.. g.Steps.Select(s => s.Text)])),
        ];

    /// <summary>The address the recipe came from, only when it is http or https.</summary>
    public static Uri? GetSourceUrl(Recipe recipe) =>
        recipe.Provenance?.SourceUrl is { Scheme: "http" or "https" } url ? url : null;
}
