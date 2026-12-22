using CsCheck;

namespace KungFood.Kitchen.Tests;

/// <summary>
/// Settings for the generated-case tests. The default seed and case count make every CI run identical.
/// Set KUNGFOOD_PROPERTY_CASES to run more cases and KUNGFOOD_PROPERTY_SEED to replay a seed that a failure printed.
/// </summary>
internal static class PropertyRun
{
    private const string DefaultSeed = "0N0XIzNsQ0O2";
    private const int DefaultCases = 1500;

    private static readonly int Cases =
        int.TryParse(Environment.GetEnvironmentVariable("KUNGFOOD_PROPERTY_CASES"), out var n)
        && n > 0
            ? n
            : DefaultCases;

    private static readonly string Seed = Environment.GetEnvironmentVariable(
        "KUNGFOOD_PROPERTY_SEED"
    )
        is { Length: > 0 } s
        ? s
        : DefaultSeed;

    /// <summary>Samples the generator and fails with the shrunk case, its seed and the message when the check returns one.</summary>
    public static void AssertHolds<T>(this Gen<T> generator, Func<T, string?> violation) =>
        generator.Sample(
            value =>
            {
                if (violation(value) is { } message)
                {
                    throw new PropertyViolationException(message);
                }
            },
            iter: Cases,
            seed: Seed,
            print: value => $"{value}"
        );
}
