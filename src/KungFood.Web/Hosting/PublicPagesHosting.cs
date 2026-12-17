using KungFood.Web.PublicPages;

namespace KungFood.Web.Hosting;

internal static class PublicPagesHosting
{
    public static WebApplicationBuilder AddPublicPages(this WebApplicationBuilder builder)
    {
        builder.Services.AddSingleton(
            new PublicPageSettings(PublicOrigin.From(builder.Configuration))
        );
        builder.Services.AddSingleton<PublicPageRenderer>();
        return builder;
    }
}
