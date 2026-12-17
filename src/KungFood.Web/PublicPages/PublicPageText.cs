namespace KungFood.Web.PublicPages;

/// <summary>The words the public pages use for counts and times.</summary>
internal static class PublicPageText
{
    /// <summary>"45 min", "1 hr 30 min", "2 hr", as the web app writes them.</summary>
    public static string Minutes(int minutes)
    {
        var hours = minutes / 60;
        var rest = minutes % 60;
        return hours == 0 ? $"{rest} min"
            : rest == 0 ? $"{hours} hr"
            : $"{hours} hr {rest} min";
    }

    public static string Recipes(int count) => count == 1 ? "1 recipe" : $"{count} recipes";

    public static string Ingredients(int count) =>
        count == 1 ? "1 ingredient" : $"{count} ingredients";
}
