using KungFood.Application.PublicCookbooks;
using KungFood.Domain.PublicCookbooks;
using KungFood.Domain.RecipePhotos;
using KungFood.Domain.Recipes;

namespace KungFood.Web.PublicPages;

/// <summary>What a page shows, made from what the use case read. No amount is worked out: the yield is the recipe's own and every line is as it was written.</summary>
internal static class PublicPageViews
{
    public static (PageHead Head, CookbookView Model) BuildCookbookPage(
        PublicCookbookPage page,
        string token,
        string origin
    )
    {
        var count = PublicPageText.FormatRecipeCount(page.Recipes.Count);
        var card = page.Recipes.ToDictionary(
            r => r.Id,
            r => new RecipeCardView(
                r.Title,
                PublicCookbookRules.BuildRecipePath(token, r.Id),
                BuildPhotoView(r.Photo, token, r.Id)
            )
        );
        var sectioned = page.Sections.SelectMany(s => s.RecipeIds).ToHashSet();
        var cards = page
            .Recipes.Where(r => !sectioned.Contains(r.Id))
            .Select(r => card[r.Id])
            .ToList();
        var sections = page
            .Sections.Select(s => new CookbookSectionView(
                s.Name,
                [.. s.RecipeIds.Select(id => card[id])]
            ))
            .ToList();
        var cover = page
            .Recipes.Where(r => PublicCookbookRules.FindPreviewVariant(r.Photo) is not null)
            .Select(r => BuildPreviewImage(r.Photo!, token, r.Id, origin))
            .FirstOrDefault();
        var description = string.IsNullOrWhiteSpace(page.Description) ? null : page.Description;
        return (
            new PageHead(
                page.Name,
                description ?? count,
                origin + PublicCookbookRules.BuildCookbookPath(token),
                "website",
                cover,
                null
            ),
            new CookbookView(page.Name, description, count, cards, sections)
        );
    }

    public static (PageHead Head, RecipeView Model) BuildRecipePage(
        PublicRecipePage page,
        string token,
        string origin
    )
    {
        var recipe = page.Recipe;
        var yield = RecipeParts.FormatYield(recipe);
        var total = RecipeParts.CalculateTotalMinutes(recipe);
        var ingredients = recipe.IngredientGroups.Sum(g => g.Lines.Count);

        var summary = new List<string>();
        if (!string.IsNullOrWhiteSpace(yield))
            summary.Add($"Makes {yield}");
        if (total is > 0 and var totalForSummary)
            summary.Add(PublicPageText.FormatMinutes(totalForSummary));
        if (ingredients > 0)
            summary.Add(PublicPageText.FormatIngredientCount(ingredients));

        var source = RecipeParts.GetSourceUrl(recipe);
        var cookbookHref = PublicCookbookRules.BuildCookbookPath(token);
        return (
            new PageHead(
                recipe.Title,
                summary.Count > 0 ? string.Join(" · ", summary) : $"From {page.CookbookName}",
                origin + PublicCookbookRules.BuildRecipePath(token, recipe.Id),
                "article",
                recipe.Photo is not null
                && PublicCookbookRules.FindPreviewVariant(recipe.Photo) is not null
                    ? BuildPreviewImage(recipe.Photo, token, recipe.Id, origin)
                    : null,
                page.JsonLd
            ),
            new RecipeView(
                recipe.Title,
                page.CookbookName,
                cookbookHref,
                BuildPhotoView(recipe.Photo, token, recipe.Id),
                RecipeParts.BuildFacts(recipe),
                RecipeParts.BuildIngredientSections(recipe),
                RecipeParts.BuildStepSections(recipe),
                recipe.Notes,
                source?.AbsoluteUri,
                source?.Host
            )
        );
    }

    private static PreviewImage BuildPreviewImage(
        RecipePhoto photo,
        string token,
        Guid recipeId,
        string origin
    )
    {
        var variant = PublicCookbookRules.FindPreviewVariant(photo)!;
        return new PreviewImage(
            origin + PublicCookbookRules.BuildPhotoPath(token, recipeId, photo, variant),
            variant.Width,
            variant.Height
        );
    }

    private static PhotoView? BuildPhotoView(RecipePhoto? photo, string token, Guid recipeId)
    {
        if (photo is null || PublicCookbookRules.FindPreviewVariant(photo) is not { } fallback)
            return null;

        var sources = new List<PhotoSource>();
        foreach (
            var (format, type) in new[]
            {
                (PhotoVariantFormat.Avif, "image/avif"),
                (PhotoVariantFormat.WebP, "image/webp"),
            }
        )
        {
            var variants = photo
                .Variants.Where(v => v.Format == format)
                .OrderBy(v => v.Edge)
                .ToList();
            if (variants.Count > 0)
                sources.Add(
                    new PhotoSource(
                        type,
                        string.Join(
                            ", ",
                            variants.Select(v =>
                                $"{PublicCookbookRules.BuildPhotoPath(token, recipeId, photo, v)} {v.Width}w"
                            )
                        )
                    )
                );
        }

        return new PhotoView(
            sources,
            PublicCookbookRules.BuildPhotoPath(token, recipeId, photo, fallback),
            photo.Width,
            photo.Height
        );
    }
}
