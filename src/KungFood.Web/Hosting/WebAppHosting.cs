namespace KungFood.Web.Hosting;

internal static class WebAppHosting
{
    /// <summary>Serves the web app's static files. Must run before routing.</summary>
    public static WebApplication UseWebApp(this WebApplication app)
    {
        app.UseStaticFiles();
        app.UseRouting();
        return app;
    }

    /// <summary>Serves the app's index page for any path no server endpoint owns.</summary>
    public static WebApplication MapWebApp(this WebApplication app)
    {
        app.MapFallbackToFile(
            "{*path:regex(^(?!((api|mcp|oauth|\\.well-known|openapi|scalar)(/|$)|c/)).*)}",
            "index.html"
        );
        // A regex constraint never matches an empty catch-all, so the root needs its own.
        app.MapFallbackToFile("/", "index.html");
        return app;
    }
}
