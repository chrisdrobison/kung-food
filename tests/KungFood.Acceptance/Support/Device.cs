using Microsoft.Playwright;

namespace KungFood.Acceptance.Support;

// A person's phone or laptop: one browser profile with its own passkey, trace and screenshot.
public sealed class Device
{
    public const float PatienceMs = 20_000;

    private IBrowserContext _context = null!;

    public IPage Page { get; private set; } = null!;

    public IAPIRequestContext Api => _context.APIRequest;

    public async Task StartAsync()
    {
        _context = await AcceptanceRun.Browser.NewContextAsync(
            new BrowserNewContextOptions { BaseURL = AcceptanceRun.WebAddress.ToString() }
        );
        _context.SetDefaultTimeout(PatienceMs);
        await _context.Tracing.StartAsync(
            new TracingStartOptions { Screenshots = true, Snapshots = true }
        );
        Page = await _context.NewPageAsync();
        await VirtualAuthenticator.AttachAsync(_context, Page);
    }

    public async Task FinishAsync(string scenario, bool failed)
    {
        string? trace = null;
        if (failed)
        {
            var dir = Artifacts.DirectoryFor(scenario);
            await Page.ScreenshotAsync(
                new PageScreenshotOptions
                {
                    Path = Path.Combine(dir, "failure.png"),
                    FullPage = true,
                }
            );
            trace = Path.Combine(dir, "trace.zip");
        }
        await _context.Tracing.StopAsync(new TracingStopOptions { Path = trace });
        await _context.CloseAsync();
    }
}
