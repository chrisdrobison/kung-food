using KungFood.Application.Cookbooks;
using KungFood.Application.Recipes;
using KungFood.Domain.RecipePhotos;
using KungFood.Domain.Recipes;
using KungFood.Kitchen;
using KungFood.Web.PublicPages;

namespace KungFood.Web.PrintPages;

internal static class PrintPageViews
{
    public static PrintCookbookView BuildPrintCookbook(
        PrintableCookbook printed,
        Guid householdId,
        bool showsPhotos
    )
    {
        var cookbook = printed.Cookbook;
        var byId = printed.Recipes.ToDictionary(r => r.Id);
        var parts = new List<(string? Name, IReadOnlyList<Guid> Ids)>
        {
            (null, cookbook.UnsectionedRecipeIds),
        };
        parts.AddRange(cookbook.Sections.Select(s => ((string?)s.Name, s.RecipeIds)));
        var shown = parts
            .Select(p => (p.Name, Ids: p.Ids.Where(byId.ContainsKey).ToList()))
            .Where(p => p.Ids.Count > 0)
            .ToList();
        var numbers = shown
            .SelectMany(p => p.Ids)
            .Select((id, i) => (id, Number: i + 1))
            .ToDictionary(x => x.id, x => x.Number);

        var contents = shown
            .Select(p => new PrintContentsPart(
                p.Name,
                [.. p.Ids.Select(id => new PrintContentsEntry(numbers[id], byId[id].Title))]
            ))
            .ToList();
        var recipes = shown
            .SelectMany(p =>
                p.Ids.Select(
                    (id, index) =>
                        BuildPrintRecipe(
                            byId[id],
                            numbers[id],
                            index == 0 ? p.Name : null,
                            householdId,
                            showsPhotos
                        )
                )
            )
            .ToList();
        return new PrintCookbookView(
            cookbook.Name,
            string.IsNullOrWhiteSpace(cookbook.Description) ? null : cookbook.Description,
            PublicPageText.FormatRecipeCount(recipes.Count),
            showsPhotos,
            showsPhotos ? "print?photos=false" : "print",
            contents,
            recipes
        );
    }

    public static PrintRecipePageView BuildPrintRecipePage(
        PrintableRecipe printed,
        Guid householdId,
        RecipeAmountView units,
        bool showsPhotos
    )
    {
        var recipe = printed.Recipe;
        var photo = PickPrintPhoto(recipe, householdId);
        var address =
            $"print?scale={Uri.EscapeDataString(printed.Factor.ToString())}&units={units}";
        var lines = printed.IngredientGroups.SelectMany(g => g.Lines);
        return new PrintRecipePageView(
            showsPhotos,
            photo is null ? null
                : showsPhotos ? address + "&photos=false"
                : address,
            new PrintRecipeView(
                null,
                null,
                recipe.Title,
                RecipeParts.BuildFacts(recipe, printed.Factor),
                showsPhotos ? photo : null,
                [
                    .. printed
                        .IngredientGroups.Where(g => g.Lines.Count > 0)
                        .Select(g => new PrintIngredientGroup(
                            g.Name,
                            [.. g.Lines.Select(BuildPrintLine)]
                        )),
                ],
                RecipeParts.BuildStepSections(recipe),
                recipe.Notes,
                RecipeParts.GetSourceUrl(recipe)?.Host,
                printed.Factor == Rational.One
                    ? null
                    : $"Scaled {RecipeAmounts.FormatFactor(printed.Factor)}. Amounts in the method are as written.",
                lines.Any(l => l.Estimate)
                    ? "~ means about: the weight is estimated from averages for that food."
                    : null
            )
        );
    }

    private static PrintIngredientLine BuildPrintLine(ShownIngredientLine line) =>
        new(
            line.Amount.Length == 0 ? line.Label : $"{line.Amount} {line.Label}",
            line.Remark switch
            {
                IngredientRemark.TasteAndAdjust => "taste and adjust",
                IngredientRemark.NotScaled => "not scaled",
                _ => null,
            }
        );

    private static PrintRecipeView BuildPrintRecipe(
        Recipe recipe,
        int number,
        string? part,
        Guid householdId,
        bool showsPhotos
    ) =>
        new(
            number,
            part,
            recipe.Title,
            RecipeParts.BuildFacts(recipe),
            showsPhotos ? PickPrintPhoto(recipe, householdId) : null,
            [
                .. RecipeParts
                    .BuildIngredientSections(recipe)
                    .Select(g => new PrintIngredientGroup(
                        g.Name,
                        [.. g.Items.Select(text => new PrintIngredientLine(text))]
                    )),
            ],
            RecipeParts.BuildStepSections(recipe),
            recipe.Notes,
            RecipeParts.GetSourceUrl(recipe)?.Host
        );

    /// <summary>The smallest WebP with an edge of at least 640, else the largest.</summary>
    private static PrintPhoto? PickPrintPhoto(Recipe recipe, Guid householdId)
    {
        if (recipe.Photo is not { State: RecipePhotoState.Ready } photo)
            return null;

        var webp = photo.Variants.Where(v => v.Format == PhotoVariantFormat.WebP).ToList();
        var variant = webp.Where(v => v.Edge >= 640).MinBy(v => v.Edge) ?? webp.MaxBy(v => v.Edge);
        return variant is null
            ? null
            : new PrintPhoto(
                $"/api/households/{householdId}/recipes/{recipe.Id}/photo/{variant.Name}?v={photo.Id:N}",
                variant.Width,
                variant.Height
            );
    }
}
