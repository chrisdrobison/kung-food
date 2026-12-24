namespace KungFood.Domain.Cookbooks;

/// <summary>Which colour a new cookbook gets, and which colour a name stands for.</summary>
public static class CookbookColours
{
    /// <summary>The colour used least among <paramref name="used"/>, the first in enum order on a tie.</summary>
    public static CookbookColour PickLeastUsed(IEnumerable<CookbookColour> used)
    {
        var counts = used.CountBy(c => c).ToDictionary();
        return Enum.GetValues<CookbookColour>().MinBy(c => counts.GetValueOrDefault(c));
    }

    /// <summary>The colour with exactly this name, or null.</summary>
    public static CookbookColour? FindByName(string? name) =>
        Enum.GetValues<CookbookColour>()
            .Cast<CookbookColour?>()
            .FirstOrDefault(c => c.ToString() == name);
}
