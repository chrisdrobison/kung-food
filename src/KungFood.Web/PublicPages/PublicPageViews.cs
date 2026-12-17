using KungFood.Application.PublicCookbooks;
using KungFood.Domain.PublicCookbooks;
using KungFood.Domain.RecipePhotos;
using KungFood.Domain.Recipes;
using KungFood.Kitchen;

namespace KungFood.Web.PublicPages;

/// <summary>What a page shows, made from what the use case read. No amount is worked out: the yield is the recipe's own and every line is as it was written.</summary>
internal static class PublicPageViews
{
    public static (PageHead Head, CookbookView Model) Cookbook(
        PublicCookbookPage page,
        string token,
        string origin
    )
    {
        var count = PublicPageText.Recipes(page.Recipes.Count);
        var card = page.Recipes.ToDictionary(
            r => r.Id,
            r => new CardView(
                r.Title,
                PublicCookbookRules.RecipePath(token, r.Id),
                PhotoOf(r.Photo, token, r.Id)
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
            .Recipes.Where(r => PublicCookbookRules.PreviewVariant(r.Photo) is not null)
            .Select(r => PreviewOf(r.Photo!, token, r.Id, origin))
            .FirstOrDefault();
        var description = string.IsNullOrWhiteSpace(page.Description) ? null : page.Description;
        return (
            new PageHead(
                page.Name,
                description ?? count,
                origin + PublicCookbookRules.CookbookPath(token),
                "website",
                cover,
                null
            ),
            new CookbookView(page.Name, description, count, cards, sections)
        );
    }

    public static (PageHead Head, RecipeView Model) Recipe(
        PublicRecipePage page,
        string token,
        string origin
    )
    {
        var recipe = page.Recipe;
        var yield = RecipeScaling.YieldText(recipe.Yield, Rational.One);
        var total = recipe.TotalMinutes
            ?? (
                recipe.PrepMinutes is { } prep && recipe.CookMinutes is { } cook
                    ? prep + cook
                    : null
            );
        var ingredients = recipe.IngredientGroups.Sum(g => g.Lines.Count);

        var facts = new List<FactView>();
        if (!string.IsNullOrWhiteSpace(yield))
            facts.Add(new FactView("Makes", yield));
        if (recipe.PrepMinutes is > 0 and var prepMinutes)
            facts.Add(new FactView("Prep", PublicPageText.Minutes(prepMinutes)));
        if (recipe.CookMinutes is > 0 and var cookMinutes)
            facts.Add(new FactView("Cook", PublicPageText.Minutes(cookMinutes)));
        if (total is > 0 and var totalMinutes)
            facts.Add(new FactView("Total", PublicPageText.Minutes(totalMinutes)));

        var summary = new List<string>();
        if (!string.IsNullOrWhiteSpace(yield))
            summary.Add($"Makes {yield}");
        if (total is > 0 and var totalForSummary)
            summary.Add(PublicPageText.Minutes(totalForSummary));
        if (ingredients > 0)
            summary.Add(PublicPageText.Ingredients(ingredients));

        var source = recipe.Provenance?.SourceUrl is { Scheme: "http" or "https" } url ? url : null;
        var cookbookHref = PublicCookbookRules.CookbookPath(token);
        return (
            new PageHead(
                recipe.Title,
                summary.Count > 0 ? string.Join(" · ", summary) : $"From {page.CookbookName}",
                origin + PublicCookbookRules.RecipePath(token, recipe.Id),
                "article",
                recipe.Photo is not null
                && PublicCookbookRules.PreviewVariant(recipe.Photo) is not null
                    ? PreviewOf(recipe.Photo, token, recipe.Id, origin)
                    : null,
                page.JsonLd
            ),
            new RecipeView(
                recipe.Title,
                page.CookbookName,
                cookbookHref,
                PhotoOf(recipe.Photo, token, recipe.Id),
                facts,
                [
                    .. recipe
                        .IngredientGroups.Where(g => g.Lines.Count > 0)
                        .Select(g => new SectionView(g.Name, [.. g.Lines.Select(l => l.Text)])),
                ],
                [
                    .. recipe
                        .StepGroups.Where(g => g.Steps.Count > 0)
                        .Select(g => new SectionView(g.Name, [.. g.Steps.Select(s => s.Text)])),
                ],
                recipe.Notes,
                source?.AbsoluteUri,
                source?.Host
            )
        );
    }

    private static PreviewImage PreviewOf(
        RecipePhoto photo,
        string token,
        Guid recipeId,
        string origin
    )
    {
        var variant = PublicCookbookRules.PreviewVariant(photo)!;
        return new PreviewImage(
            origin + PublicCookbookRules.PhotoPath(token, recipeId, photo, variant),
            variant.Width,
            variant.Height
        );
    }

    private static PhotoView? PhotoOf(RecipePhoto? photo, string token, Guid recipeId)
    {
        if (photo is null || PublicCookbookRules.PreviewVariant(photo) is not { } fallback)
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
                                $"{PublicCookbookRules.PhotoPath(token, recipeId, photo, v)} {v.Width}w"
                            )
                        )
                    )
                );
        }

        return new PhotoView(
            sources,
            PublicCookbookRules.PhotoPath(token, recipeId, photo, fallback),
            photo.Width,
            photo.Height
        );
    }
}
