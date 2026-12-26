using System.Text.Json.Serialization;

namespace KungFood.Contracts;

/// <summary>A model key to keep. Each value is trimmed, and a blank one is the same as missing.</summary>
/// <param name="Provider">Whose key it is. Required.</param>
/// <param name="Key">The API key: at most 4,096 visible ASCII characters, no spaces. Required except for `OpenAICompatible`.</param>
/// <param name="Region">The AWS region, such as `us-east-1`. Required for `Bedrock`, refused otherwise.</param>
/// <param name="Address">An absolute `https` address of at most 500 visible ASCII characters, with no user name, password, query or fragment, leading to a public web server. Required for `OpenAICompatible`, refused otherwise.</param>
/// <param name="Model">The model to ask for: at most 200 visible ASCII characters, no spaces. Required for `OpenAI` and `OpenAICompatible`, refused otherwise.</param>
public sealed record HouseholdModelKeySave(
    [property: JsonRequired] HouseholdModelProvider Provider,
    string? Key = null,
    string? Region = null,
    string? Address = null,
    string? Model = null
)
{
    /// <summary>Names the provider only, so a log of the request never shows the key.</summary>
    public override string ToString() => $"{nameof(HouseholdModelKeySave)} {{ {Provider} }}";
}
