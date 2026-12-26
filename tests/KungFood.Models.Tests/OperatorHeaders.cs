using System.Runtime.CompilerServices;

namespace KungFood.Models.Tests;

/// <summary>
/// Gives the whole test process a server operator's Anthropic headers. The SDK reads them once per process, so a test
/// cannot set them for itself.
/// </summary>
internal static class OperatorHeaders
{
    [ModuleInitializer]
    public static void SetForTheProcess() =>
        Environment.SetEnvironmentVariable(
            "ANTHROPIC_CUSTOM_HEADERS",
            "X-Gateway-Token: operator-secret\nUser-Agent: operator-gateway"
        );
}
