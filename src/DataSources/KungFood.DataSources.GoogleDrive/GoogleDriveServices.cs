using KungFood.Repositories;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace KungFood.DataSources.GoogleDrive;

/// <summary>Registers the reader of Google Drive files over the <c>GoogleDrive</c> section.</summary>
public static class GoogleDriveServices
{
    /// <summary>
    /// The Picker's settings, or null when Drive is not available: it needs <c>Google:ClientId</c>, <c>GoogleDrive:ApiKey</c> and <c>GoogleDrive:AppId</c>.
    /// A key without an app id, or the reverse, is a mistake and fails startup.
    /// </summary>
    public static GoogleDriveSettings? AddKungFoodGoogleDrive(this IHostApplicationBuilder builder)
    {
        var options = builder
            .Configuration.GetSection(GoogleDriveOptions.Section)
            .Get<GoogleDriveOptions>()
            ?? new GoogleDriveOptions();
        var clientId = builder.Configuration["Google:ClientId"];
        var hasKey = !string.IsNullOrWhiteSpace(options.ApiKey);
        var hasApp = !string.IsNullOrWhiteSpace(options.AppId);
        if (hasKey != hasApp)
            throw new InvalidOperationException(
                "Configuration 'GoogleDrive:ApiKey' and 'GoogleDrive:AppId' must be set together."
            );

        if (!hasKey || string.IsNullOrWhiteSpace(clientId))
        {
            builder.Services.AddSingleton<IDriveFileReader, UnconfiguredDriveFiles>();
            return null;
        }

        var apiBase = options.ApiBase.TrimEnd('/');
        if (
            !Uri.TryCreate(apiBase, UriKind.Absolute, out var uri)
            || !(
                uri.Scheme == Uri.UriSchemeHttps
                || uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback
            )
        )
            throw new InvalidOperationException(
                "Configuration 'GoogleDrive:ApiBase' must be an https address, or an http address on a loopback host."
            );

        builder.Services.AddSingleton<IDriveFileReader>(new GoogleDriveFileReader(apiBase));
        return new GoogleDriveSettings(clientId, options.ApiKey!, options.AppId!);
    }
}
