namespace KungFood.DataSources.RecipePages;

/// <summary>One group of ingredient lines as a recipe plugin's markup gives it, before it is matched with the structured lines.</summary>
internal sealed record PageIngredientGroup(string? Name, IReadOnlyList<string> Lines)
{
    /// <summary>A heading as a group name: plain text, no trailing colon, null when nothing is left.</summary>
    public static string? NameFrom(string? heading)
    {
        var name = TextCleaner.Clean(heading).TrimEnd(':', '：').Trim();
        return name.Length == 0 ? null : name;
    }
}
