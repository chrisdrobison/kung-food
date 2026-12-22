using KungFood.Repositories;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace KungFood.DataSources.OpenFoodFacts;

/// <summary>Registers the barcode lookup over the <c>OpenFoodFacts</c> section.</summary>
public static class OpenFoodFactsServices
{
    public static void AddKungFoodOpenFoodFacts(this IHostApplicationBuilder builder)
    {
        var options = builder
            .Configuration.GetSection(OpenFoodFactsOptions.Section)
            .Get<OpenFoodFactsOptions>()
            ?? new OpenFoodFactsOptions();
        if (!options.Enabled)
        {
            builder.Services.AddSingleton<IProductLookup, UnconfiguredProductLookup>();
            return;
        }

        var baseUrl = options.BaseUrl.TrimEnd('/');
        if (
            !Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri)
            || !(
                uri.Scheme == Uri.UriSchemeHttps
                || uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback
            )
        )
            throw new InvalidOperationException(
                "Configuration 'OpenFoodFacts:BaseUrl' must be an https address, or an http address on a loopback host."
            );

        builder.Services.AddSingleton<IProductLookup>(new OpenFoodFactsProductLookup(baseUrl));
    }
}
