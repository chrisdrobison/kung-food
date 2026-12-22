using System.Text.RegularExpressions;
using KungFood.Acceptance.Support;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace KungFood.Acceptance.Screens;

/// <summary>The short messages that show over the page and fade by themselves.</summary>
public static partial class Toasts
{
    public static Task ShouldSayAsync(Device device, string words) =>
        Expect(
                device
                    .Page.GetByRole(AriaRole.Region, new() { NameRegex = MatchNotificationsName() })
                    .GetByRole(AriaRole.Listitem)
                    .Filter(new() { HasText = words })
                    .First
            )
            .ToBeVisibleAsync();

    [GeneratedRegex("^Notifications")]
    private static partial Regex MatchNotificationsName();
}
