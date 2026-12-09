namespace KungFood.DataSources.Models;

/// <summary>Which service answers model calls. <see cref="None"/> means no model is configured.</summary>
public enum ModelProvider
{
    None,
    Bedrock,
    Anthropic,
    OpenAI,
    OpenAICompatible,
}
