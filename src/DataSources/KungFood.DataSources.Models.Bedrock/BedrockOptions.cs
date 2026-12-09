namespace KungFood.DataSources.Models.Bedrock;

/// <summary>The <c>Models:Bedrock</c> section. Credentials come from the default AWS chain unless a profile is named.</summary>
public sealed class BedrockOptions
{
    public const string Section = "Models:Bedrock";

    /// <summary>The AWS region of the Bedrock endpoint, such as <c>us-east-1</c>. With none, the provider counts as not set up.</summary>
    public string? Region { get; init; }

    /// <summary>A named profile in the shared AWS config to take credentials from, instead of the default chain.</summary>
    public string? Profile { get; init; }
}
