using System.ComponentModel;

namespace KungFood.DataSources.Models.OpenAI;

/// <summary>The <c>Models:OpenAICompatible</c> section: any service that speaks the chat completions API, such as OpenRouter or Ollama.</summary>
public sealed class OpenAICompatibleOptions
{
    public const string Section = "Models:OpenAICompatible";

    /// <summary>The API root, such as <c>https://openrouter.ai/api/v1</c> or <c>http://localhost:11434/v1</c>. With none, the provider counts as not set up.</summary>
    public string? BaseAddress { get; init; }

    /// <summary>The key to send. A service that needs none, such as a local Ollama, can leave it out.</summary>
    [PasswordPropertyText]
    public string? ApiKey { get; init; }
}
