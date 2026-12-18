using Microsoft.Playwright;

namespace KungFood.Acceptance.Support;

public static class AcceptanceRun
{
    public static Uri WebAddress { get; internal set; } = null!;

    public static Uri MailAddress { get; internal set; } = null!;

    public static IBrowser Browser { get; internal set; } = null!;
}
