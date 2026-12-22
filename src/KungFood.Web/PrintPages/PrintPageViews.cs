using KungFood.Application.Cookbooks;
using KungFood.Domain.RecipePhotos;
using KungFood.Domain.Recipes;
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
            RecipeParts.BuildIngredientSections(recipe),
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
