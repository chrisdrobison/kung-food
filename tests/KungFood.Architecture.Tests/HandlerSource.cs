using System.Text.RegularExpressions;

namespace KungFood.Architecture.Tests;

internal static class HandlerSource
{
    public const string InteractorsFolder = "src/KungFood.Interactors/";

    private const string ArchitectureTestsFolder = "tests/KungFood.Architecture.Tests/";

    private static readonly Regex HandlerSignals = new(
        @"\[WolverineHandler\]|\bIWolverineHandler\b|\b(?:Handle|HandleAsync|Consume|ConsumeAsync)\s*\(\s*(?:\[[^\]]*\]\s*)?[\w.<>?,\[\]]+\s+\w+"
    );

    // Every hand-written file that declares a handler, wherever it lives.
    public static IReadOnlyList<SourceFile> HandlerFiles() =>
        [
            .. SourceTree
                .CSharpFiles("src", "tests")
                .Where(file =>
                    !file.Path.StartsWith(ArchitectureTestsFolder, StringComparison.Ordinal)
                )
                .Where(file => IsHandlerFile(file.Text)),
        ];

    // ASP.NET Core's authorization result handler has a HandleAsync of its own; it is not a message handler.
    public static bool IsHandlerFile(string source) =>
        HandlerSignals.IsMatch(source)
        && !source.Contains("IAuthorizationMiddlewareResultHandler", StringComparison.Ordinal);

    public static bool CarriesWolverineHandler(string source) =>
        source.Contains("[WolverineHandler]", StringComparison.Ordinal);
}
