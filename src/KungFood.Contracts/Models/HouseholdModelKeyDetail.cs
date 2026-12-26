namespace KungFood.Contracts;

/// <summary>What is kept of a household's model key. The key itself is never given back.</summary>
/// <param name="Provider">Whose key it is, or null when what is kept names a provider this server does not know.</param>
/// <param name="Region">The AWS region, for `Bedrock`.</param>
/// <param name="Address">The service's address, for `OpenAICompatible`.</param>
/// <param name="Model">The model asked for, for `OpenAI` and `OpenAICompatible`.</param>
/// <param name="HasKey">Whether a key is kept; an `OpenAICompatible` service may have none.</param>
/// <param name="SavedAt">When it was saved.</param>
/// <param name="NeedsSavingAgain">Whether the kept key can no longer be opened, so it has to be saved again.</param>
public sealed record HouseholdModelKeyDetail(
    HouseholdModelProvider? Provider,
    string? Region,
    string? Address,
    string? Model,
    bool HasKey,
    DateTimeOffset SavedAt,
    bool NeedsSavingAgain
);
