namespace KungFood.Web.PublicPages;

internal static class PublicPageHeaders
{
    /// <summary>The headers of every public response. A page that is not there is never cached.</summary>
    public static void Apply(HttpResponse response, bool page, bool gone = false)
    {
        response.Headers["X-Robots-Tag"] = "noindex, nofollow";
        response.Headers["Referrer-Policy"] = "no-referrer";
        response.Headers.XContentTypeOptions = "nosniff";
        if (!page)
            return;

        response.Headers.CacheControl = gone ? "no-store" : "private, no-cache";
        response.Headers.ContentSecurityPolicy = PublicPageStyles.ContentSecurityPolicy;
    }
}
