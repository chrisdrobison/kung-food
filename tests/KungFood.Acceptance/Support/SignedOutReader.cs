using KungFood.Acceptance.Screens;

namespace KungFood.Acceptance.Support;

// Someone with a link and no account, in a browser with JavaScript off.
public sealed class SignedOutReader
{
    public Device Device { get; } = new();

    public PublicPageScreen Page { get; }

    public bool Started { get; private set; }

    public SignedOutReader() => Page = new PublicPageScreen(Device);

    public async Task StartAsync()
    {
        await Device.StartAsync(javaScript: false);
        Started = true;
    }

    public Task FinishAsync(string scenario, bool failed) =>
        Started
            ? Device.FinishAsync($"{scenario} (signed-out reader)", failed)
            : Task.CompletedTask;
}
