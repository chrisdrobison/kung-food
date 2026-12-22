using System.Text.RegularExpressions;

namespace KungFood.Architecture.Tests;

internal static class HandlerSource
{
    public const string InteractorsFolder = "src/KungFood.Interactors/";

    private const string ArchitectureTestsFolder = "tests/KungFood.Architecture.Tests/";

    private static readonly Regex HandlerSignals = new(
        @"\[WolverineHandler\]|\bIWolverineHandler\b|\b(?:Handle|HandleAsync|Consume|ConsumeAsync)\s*\(\s*(?:\[[^\]]*\]\s*)?[\w.<>?,\[\]]+\s+\w+"
    );

    /// <summary>Reads every hand-written file that declares a handler.</summary>
    public static IReadOnlyList<SourceFile> FindHandlerFiles() =>
        [
            .. SourceTree
                .ReadCSharpFiles("src", "tests")
                .Where(file =>
                    !file.Path.StartsWith(ArchitectureTestsFolder, StringComparison.Ordinal)
                )
                .Where(file => IsHandlerFile(file.Text)),
        ];

    /// <summary>Tells whether source declares a message handler, not an ASP.NET Core or OpenIddict HandleAsync.</summary>
    public static bool IsHandlerFile(string source) =>
        HandlerSignals.IsMatch(source)
        && !source.Contains("IAuthorizationMiddlewareResultHandler", StringComparison.Ordinal)
        && !source.Contains("IOpenIddictServerHandler<", StringComparison.Ordinal);

    public static bool CarriesWolverineHandler(string source) =>
        source.Contains("[WolverineHandler]", StringComparison.Ordinal);
}
