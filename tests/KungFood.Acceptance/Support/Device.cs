using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace KungFood.Acceptance.Support;

/// <summary>A person's phone or laptop: a browser profile with its own passkey, trace and screenshot.</summary>
public sealed class Device
{
    public const float PatienceMs = 20_000;

    private static readonly Regex ShoppingListApi = new("/api/households/[^/]+/shopping-list");

    private IBrowserContext _context = null!;

    public IPage Page { get; private set; } = null!;

    public IAPIRequestContext Api => _context.APIRequest;

    public async Task StartAsync(bool phone = false, bool javaScript = true)
    {
        var options = new BrowserNewContextOptions
        {
            BaseURL = AcceptanceRun.WebAddress.ToString(),
            JavaScriptEnabled = javaScript,
        };
        if (phone)
        {
            options.ViewportSize = new ViewportSize { Width = 390, Height = 844 };
            options.DeviceScaleFactor = 3;
            options.IsMobile = true;
            options.HasTouch = true;
        }
        _context = await AcceptanceRun.Browser.NewContextAsync(options);
        _context.SetDefaultTimeout(PatienceMs);
        await _context.Tracing.StartAsync(
            new TracingStartOptions { Screenshots = true, Snapshots = true }
        );
        Page = await _context.NewPageAsync();
        if (javaScript)
            await VirtualAuthenticator.AttachAsync(_context, Page);
    }

    public Task<IPage> OpenNewPageAsync() => _context.NewPageAsync();

    /// <summary>Makes this the tab the person works in.</summary>
    public void SwitchToPage(IPage page) => Page = page;

    public Task SetOfflineAsync(bool offline) => _context.SetOfflineAsync(offline);

    /// <summary>Blocks only the shopping list's requests.</summary>
    public Task CutOffShoppingListAsync() =>
        _context.RouteAsync(ShoppingListApi, route => route.AbortAsync());

    public Task RestoreShoppingListAsync() => _context.UnrouteAsync(ShoppingListApi);

    public async Task FinishAsync(string scenario, bool failed)
    {
        string? trace = null;
        if (failed)
        {
            var dir = Artifacts.GetScenarioDirectory(scenario);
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
