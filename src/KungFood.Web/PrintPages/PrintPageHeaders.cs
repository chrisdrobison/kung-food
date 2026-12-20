namespace KungFood.Web.PrintPages;

internal static class PrintPageHeaders
{
    public static void Apply(HttpResponse response)
    {
        response.Headers["X-Robots-Tag"] = "noindex, nofollow";
        response.Headers["Referrer-Policy"] = "no-referrer";
        response.Headers.XContentTypeOptions = "nosniff";
        response.Headers.CacheControl = "private, no-cache";
        response.Headers.ContentSecurityPolicy = PrintPageStyles.ContentSecurityPolicy;
    }
}
