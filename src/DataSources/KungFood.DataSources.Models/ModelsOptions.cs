using KungFood.Domain.Models;
using Microsoft.Extensions.Configuration;

namespace KungFood.DataSources.Models;

/// <summary>The <c>Models</c> section: which provider answers, the monthly cap, and the routing table.</summary>
public sealed class ModelsOptions
{
    public const string Section = "Models";

    /// <summary>Which service answers model calls. <c>None</c> leaves model features off.</summary>
    public ModelProvider Provider { get; init; } = ModelProvider.None;

    /// <summary>What one household may spend a calendar month (UTC), in US dollars. The starting value: a default saved on the admin Settings page wins, and a household's own budget wins over both.</summary>
    public decimal MonthlyCapUsd { get; init; } = ModelBudget.DefaultMonthlyCapUsd;

    /// <summary>The most tokens a call may generate.</summary>
    public int MaxOutputTokens { get; init; } = 4096;

    /// <summary>How long one call may take before the model counts as unavailable.</summary>
    public TimeSpan RequestTimeout { get; init; } = TimeSpan.FromSeconds(90);

    /// <summary>Capability name, then provider name, to the route. Entries here replace the built-in ones.</summary>
    public Dictionary<string, Dictionary<string, ModelRoute>> Routing { get; init; } = [];

    public static ModelsOptions From(IConfiguration configuration) =>
        configuration.GetSection(Section).Get<ModelsOptions>() ?? new ModelsOptions();
}
