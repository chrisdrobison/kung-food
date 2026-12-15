namespace KungFood.Web.Hosting;

internal static class WebAppHosting
{
    // Static files must run before routing, or the fallback endpoint would shadow them.
    public static WebApplication UseWebApp(this WebApplication app)
    {
        app.UseStaticFiles();
        app.UseRouting();
        return app;
    }

    // Any path nothing else handles gets the app's index page so deep links reach the client router.
    // The API, the MCP endpoint, the OAuth endpoints, the API's document and its reference are left out, so an unknown one is a 404 and not a page.
    public static WebApplication MapWebApp(this WebApplication app)
    {
        app.MapFallbackToFile(
            "{*path:regex(^(?!(api|mcp|oauth|\\.well-known|openapi|scalar)(/|$)).*)}",
            "index.html"
        );
        return app;
    }
}
