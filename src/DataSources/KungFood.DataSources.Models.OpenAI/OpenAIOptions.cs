using System.ComponentModel;

namespace KungFood.DataSources.Models.OpenAI;

/// <summary>The <c>Models:OpenAI</c> section.</summary>
public sealed class OpenAIOptions
{
    public const string Section = "Models:OpenAI";

    /// <summary>The OpenAI API key. With none, the provider counts as not set up.</summary>
    [PasswordPropertyText]
    public string? ApiKey { get; init; }
}
