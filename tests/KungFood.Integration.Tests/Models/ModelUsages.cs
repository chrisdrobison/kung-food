using KungFood.Domain.Models;

namespace KungFood.Integration.Tests.Models;

/// <summary>Model usage records with a known cost.</summary>
internal static class ModelUsages
{
    /// <summary>Creates the usage of one ordinary call.</summary>
    public static ModelUsage CreateUsage() => new("a-model", 2_000, 400, new ModelPrice(1m, 5m));

    /// <summary>Creates a usage that costs more than any monthly cap.</summary>
    public static ModelUsage CreateOverCapUsage() =>
        new("a-model", 2, 0, new ModelPrice(1_000_000m, 0m));

    /// <summary>Creates a usage that costs the given amount.</summary>
    public static ModelUsage CreateUsageCosting(decimal usd) =>
        new("a-model", (long)(usd * 1_000_000m), 0, new ModelPrice(1m, 0m));
}
