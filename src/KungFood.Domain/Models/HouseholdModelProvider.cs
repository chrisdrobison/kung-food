namespace KungFood.Domain.Models;

/// <summary>A model provider a household can keep its own key for.</summary>
public enum HouseholdModelProvider
{
    Anthropic,
    OpenAI,
    Bedrock,
    OpenAICompatible,
}
