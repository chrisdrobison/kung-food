using Microsoft.Playwright;
using Reqnroll;

namespace KungFood.Acceptance.Support;

[Binding]
internal static class RunHooks
{
    private static SystemUnderTest _system = null!;
    private static IPlaywright _playwright = null!;

    [BeforeTestRun]
    public static async Task StartSystemAndBrowser()
    {
        _system = new SystemUnderTest();
        await _system.StartAsync();
        AcceptanceRun.WebAddress = _system.WebAddress;
        AcceptanceRun.MailAddress = _system.MailAddress;

        Assertions.SetDefaultExpectTimeout(Device.PatienceMs);
        _playwright = await Playwright.CreateAsync();
        AcceptanceRun.Browser = await _playwright.Chromium.LaunchAsync(
            new BrowserTypeLaunchOptions { Headless = !IsHeaded() }
        );
        await AppWarmer.LoadSignInScreenAsync(AcceptanceRun.Browser, AcceptanceRun.WebAddress);
    }

    [AfterTestRun]
    public static async Task StopSystemAndBrowser()
    {
        await AcceptanceRun.Browser.CloseAsync();
        _playwright.Dispose();
        await _system.DisposeAsync();
    }

    private static bool IsHeaded() =>
        Environment.GetEnvironmentVariable("ACCEPTANCE_HEADED") == "1";
}
