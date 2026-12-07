namespace KungFood.Web;

internal static class WebAppHosting
{
    // Static files must run before routing, or the fallback endpoint would shadow them.
    public static WebApplication UseWebApp(this WebApplication app)
    {
        app.UseStaticFiles();
        app.UseRouting();
        return app;
    }

    public static WebApplication MapApi(this WebApplication app)
    {
        app.MapGet("/api/ping", () => Results.Json(new { message = "pong" }));
        app.Map("/api/{**path}", () => Results.NotFound());
        return app;
    }

    // Any path nothing else handles gets the app's index page so deep links reach the client router.
    public static WebApplication MapWebApp(this WebApplication app)
    {
        app.MapFallbackToFile("{*path}", "index.html");
        return app;
    }
}
