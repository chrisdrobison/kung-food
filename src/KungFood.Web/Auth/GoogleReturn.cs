namespace KungFood.Web.Auth;

internal static class GoogleReturn
{
    // A browser navigation asks for a page; a script or a test asks for JSON or nothing.
    public static bool IsNavigation(HttpRequest request) =>
        request.Headers.Accept.ToString().Contains("text/html", StringComparison.OrdinalIgnoreCase);

    // Only a fixed app path and a refusal's fixed name, never anything the request supplied.
    public static string PathFor(Problem problem, bool linking) =>
        $"{(linking ? "/account" : "/sign-in")}?problem={problem.Slug}";
}
