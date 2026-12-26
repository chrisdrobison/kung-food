using KungFood.Domain.Models;

namespace KungFood.DataSources.Models;

/// <summary>Finds the model and price for a capability on a provider: the configured route, else the built-in one.</summary>
internal static class ModelRouting
{
    private static readonly Dictionary<
        (ModelCapability, ModelProvider),
        (string, ModelPrice)
    > BuiltIn = new()
    {
        [(ModelCapability.ExtractRecipe, ModelProvider.Bedrock)] = (
            "global.anthropic.claude-haiku-5-5",
            new ModelPrice(0.10m, 0.50m)
        ),
        [(ModelCapability.ExtractRecipe, ModelProvider.Anthropic)] = (
            "claude-haiku-5-5",
            new ModelPrice(0.10m, 0.50m)
        ),
        [(ModelCapability.ReadIngredientLines, ModelProvider.Bedrock)] = (
            "global.anthropic.claude-haiku-5-5",
            new ModelPrice(0.10m, 0.50m)
        ),
        [(ModelCapability.ReadIngredientLines, ModelProvider.Anthropic)] = (
            "claude-haiku-5-5",
            new ModelPrice(0.10m, 0.50m)
        ),
        [(ModelCapability.ReadRecipeFromImage, ModelProvider.Bedrock)] = (
            "global.anthropic.claude-haiku-5-5",
            new ModelPrice(0.10m, 0.50m)
        ),
        [(ModelCapability.ReadRecipeFromImage, ModelProvider.Anthropic)] = (
            "claude-haiku-5-5",
            new ModelPrice(0.10m, 0.50m)
        ),
        [(ModelCapability.ReadWeekWishes, ModelProvider.Bedrock)] = (
            "global.anthropic.claude-haiku-5-5",
            new ModelPrice(0.10m, 0.50m)
        ),
        [(ModelCapability.ReadWeekWishes, ModelProvider.Anthropic)] = (
            "claude-haiku-5-5",
            new ModelPrice(0.10m, 0.50m)
        ),
        [(ModelCapability.ReadPantryPhoto, ModelProvider.Bedrock)] = (
            "global.anthropic.claude-haiku-5-5",
            new ModelPrice(0.10m, 0.50m)
        ),
        [(ModelCapability.ReadPantryPhoto, ModelProvider.Anthropic)] = (
            "claude-haiku-5-5",
            new ModelPrice(0.10m, 0.50m)
        ),
        [(ModelCapability.ReadReceipt, ModelProvider.Bedrock)] = (
            "global.anthropic.claude-haiku-5-5",
            new ModelPrice(0.10m, 0.50m)
        ),
        [(ModelCapability.ReadReceipt, ModelProvider.Anthropic)] = (
            "claude-haiku-5-5",
            new ModelPrice(0.10m, 0.50m)
        ),
        [(ModelCapability.SuggestCookbookSections, ModelProvider.Bedrock)] = (
            "global.anthropic.claude-haiku-5-5",
            new ModelPrice(0.10m, 0.50m)
        ),
        [(ModelCapability.SuggestCookbookSections, ModelProvider.Anthropic)] = (
            "claude-haiku-5-5",
            new ModelPrice(0.10m, 0.50m)
        ),
        [(ModelCapability.SuggestCookbookTags, ModelProvider.Bedrock)] = (
            "global.anthropic.claude-haiku-5-5",
            new ModelPrice(0.10m, 0.50m)
        ),
        [(ModelCapability.SuggestCookbookTags, ModelProvider.Anthropic)] = (
            "claude-haiku-5-5",
            new ModelPrice(0.10m, 0.50m)
        ),
        [(ModelCapability.SuggestSubstitutes, ModelProvider.Bedrock)] = (
            "global.anthropic.claude-haiku-5-5",
            new ModelPrice(0.10m, 0.50m)
        ),
        [(ModelCapability.SuggestSubstitutes, ModelProvider.Anthropic)] = (
            "claude-haiku-5-5",
            new ModelPrice(0.10m, 0.50m)
        ),
    };

    /// <summary>The route this app ships with, whatever is configured, or null when there is none.</summary>
    public static (string Model, ModelPrice Price)? FindBuiltIn(
        ModelCapability capability,
        ModelProvider provider
    ) => BuiltIn.TryGetValue((capability, provider), out var route) ? route : null;

    /// <summary>The route, or null with the reason there is none.</summary>
    public static (string Model, ModelPrice Price)? Find(
        ModelsOptions options,
        ModelCapability capability,
        ModelProvider provider,
        out string? problem
    )
    {
        problem = null;
        var configured = options
            .Routing.Where(c =>
                string.Equals(c.Key, capability.ToString(), StringComparison.OrdinalIgnoreCase)
            )
            .SelectMany(c => c.Value)
            .Where(p =>
                string.Equals(p.Key, provider.ToString(), StringComparison.OrdinalIgnoreCase)
            )
            .Select(p => p.Value)
            .FirstOrDefault();

        if (configured is null)
        {
            if (FindBuiltIn(capability, provider) is { } builtIn)
                return builtIn;
            problem = $"no model is routed for {capability} on {provider}";
            return null;
        }

        if (
            configured is not { Model: { Length: > 0 } model }
            || configured.InputPerMillionUsd is not { } input
            || configured.OutputPerMillionUsd is not { } output
            || input < 0
            || output < 0
        )
        {
            problem =
                $"the route for {capability} on {provider} needs a model and non-negative input and output prices";
            return null;
        }

        return (model, new ModelPrice(input, output));
    }
}
