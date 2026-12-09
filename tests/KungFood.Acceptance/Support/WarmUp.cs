using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Support;

// The AppHost reports the Vite dev server running when its process starts, before it has transformed the app.
// One real visit to the first screen, before any scenario, pays that cold start outside every scenario's timeout.
internal static class WarmUp
{
    private static readonly TimeSpan Deadline = TimeSpan.FromMinutes(3);

    public static async Task SignInScreenAsync(IBrowser browser, Uri webAddress)
    {
        var context = await browser.NewContextAsync(
            new BrowserNewContextOptions { BaseURL = webAddress.ToString() }
        );
        try
        {
            var page = await context.NewPageAsync();
            var heading = page.GetByRole(
                AriaRole.Heading,
                new() { Name = "Sign in", Exact = true }
            );
            var started = DateTime.UtcNow;
            Exception? last = null;
            while (DateTime.UtcNow - started < Deadline)
            {
                try
                {
                    await page.GotoAsync("/", new() { Timeout = 30_000 });
                    await Expect(heading).ToBeVisibleAsync(new() { Timeout = 30_000 });
                    return;
                }
                catch (Exception ex) when (ex is PlaywrightException or TimeoutException)
                {
                    last = ex;
                    await Task.Delay(1_000);
                }
            }
            throw new InvalidOperationException(
                $"The web app at {webAddress} did not serve the sign-in screen within {Deadline.TotalSeconds:0} seconds.",
                last
            );
        }
        finally
        {
            await context.CloseAsync();
        }
    }
}
