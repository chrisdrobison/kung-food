namespace KungFood.DataSources.Models;

/// <summary>The model that does a capability on one provider, and its price in US dollars per million tokens. A route with no price is not used.</summary>
public sealed class ModelRoute
{
    /// <summary>The provider's identifier of the model, such as a Bedrock model or inference profile ID.</summary>
    public string? Model { get; init; }

    /// <summary>The price of a million input tokens, in US dollars. Without it the route is not used.</summary>
    public decimal? InputPerMillionUsd { get; init; }

    /// <summary>The price of a million output tokens, in US dollars. Without it the route is not used.</summary>
    public decimal? OutputPerMillionUsd { get; init; }
}
