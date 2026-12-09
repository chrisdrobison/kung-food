namespace KungFood.DataSources.Models;

/// <summary>The model that does a capability on one provider, and its price in US dollars per million tokens. A route with no price is not used.</summary>
public sealed class ModelRoute
{
    public string? Model { get; init; }

    public decimal? InputPerMillionUsd { get; init; }

    public decimal? OutputPerMillionUsd { get; init; }
}
