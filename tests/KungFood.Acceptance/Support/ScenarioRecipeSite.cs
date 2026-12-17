using KungFood.StandIns;

namespace KungFood.Acceptance.Support;

// A recipe web site of the scenario's own, serving one of the saved pages under /recipe. It is the only site the API fetches.
public sealed class ScenarioRecipeSite
{
    private StandInRecipeSite? _site;

    public Uri Recipe =>
        (_site ?? throw new InvalidOperationException("No recipe site was published.")).UrlOf(
            "/recipe"
        );

    public async Task PublishAsync(
        string fixture,
        bool withPhoto = false,
        bool refusingRobots = false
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
            refusingRobots ? "User-agent: *\nDisallow: /\n" : null
        );
    }

    public async Task StopAsync()
    {
        if (_site is not null)
            await _site.DisposeAsync();
    }
}
