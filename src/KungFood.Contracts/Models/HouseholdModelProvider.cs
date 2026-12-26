using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>A model provider a household can keep its own key for.</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum HouseholdModelProvider
{
    /// <summary>Anthropic's API.</summary>
    Anthropic,

    /// <summary>OpenAI's API.</summary>
    OpenAI,

    /// <summary>Amazon Bedrock, with a Bedrock API key.</summary>
    Bedrock,

    /// <summary>A service that speaks OpenAI's chat completions, at an address of its own.</summary>
    OpenAICompatible,
}
