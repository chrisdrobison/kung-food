namespace KungFood.Web.Auth;

internal static class GoogleReturn
{
    /// <summary>Whether the request is a browser navigation, which accepts HTML.</summary>
    public static bool IsNavigation(HttpRequest request) =>
        request.Headers.Accept.ToString().Contains("text/html", StringComparison.OrdinalIgnoreCase);

    /// <summary>The app page showing a refusal; holds nothing the request supplied.</summary>
    public static string BuildProblemPath(Problem problem, bool linking) =>
        $"{(linking ? "/account" : "/sign-in")}?problem={problem.Slug}";
}
