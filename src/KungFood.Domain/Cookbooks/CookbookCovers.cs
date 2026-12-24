namespace KungFood.Domain.Cookbooks;

/// <summary>Which recipe a cookbook's picture comes from.</summary>
public static class CookbookCovers
{
    /// <summary>
    /// The chosen recipe while it is in the cookbook; else the first in order with a ready photo; else the first. Null when the cookbook
    /// holds no recipe.
    /// </summary>
    public static CoverPick? PickCover(
        Guid? chosen,
        IReadOnlyList<Guid> recipeIds,
        IReadOnlySet<Guid> withReadyPhoto
    )
    {
        if (chosen is { } id && recipeIds.Contains(id))
            return new CoverPick(id, true);
        if (recipeIds.Count == 0)
            return null;
        var shown = recipeIds.Where(withReadyPhoto.Contains).Cast<Guid?>().FirstOrDefault();
        return new CoverPick(shown ?? recipeIds[0], false);
    }
}
