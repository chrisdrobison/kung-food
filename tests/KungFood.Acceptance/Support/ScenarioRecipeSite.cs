using KungFood.StandIns;

namespace KungFood.Acceptance.Support;

/// <summary>The scenario's recipe web site, serving a saved page under /recipe.</summary>
public sealed class ScenarioRecipeSite
{
    private StandInRecipeSite? _site;

    public Uri Recipe =>
        (_site ?? throw new InvalidOperationException("No recipe site was published.")).BuildUrl(
            "/recipe"
        );

    public async Task PublishAsync(
        string fixture,
        bool withPhoto = false,
        bool refusingTheImporter = false
    )
    {
        var html = await File.ReadAllTextAsync(
            Path.Combine(AppContext.BaseDirectory, "fixtures", "recipe-pages", $"{fixture}.html")
        );
        _site = await StandInRecipeSite.StartAsync(
            new Dictionary<string, string> { ["/recipe"] = html },
            withPhoto
                ? new Dictionary<string, byte[]>
                {
                    ["/images/lentil-stew.jpg"] = await File.ReadAllBytesAsync(
                        Path.Combine(
                            AppContext.BaseDirectory,
                            "fixtures",
                            "images",
                            "orientation-1.jpg"
                        )
                    ),
                }
                : null,
            refusingTheImporter
        );
    }

    public async Task StopAsync()
    {
        if (_site is not null)
            await _site.DisposeAsync();
    }
}
