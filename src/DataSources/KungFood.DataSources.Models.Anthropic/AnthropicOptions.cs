using System.ComponentModel;

namespace KungFood.DataSources.Models.Anthropic;

/// <summary>The <c>Models:Anthropic</c> section.</summary>
public sealed class AnthropicOptions
{
    public const string Section = "Models:Anthropic";

    /// <summary>The Anthropic API key. With none, the provider counts as not set up.</summary>
    [PasswordPropertyText]
    public string? ApiKey { get; init; }
}
