namespace KungFood.Web.Hosting;

internal static class StorageChecksHosting
{
    public static WebApplicationBuilder AddStorageChecks(this WebApplicationBuilder builder)
    {
        builder.Services.AddHostedService<StorageChecksService>();
        return builder;
    }
}
