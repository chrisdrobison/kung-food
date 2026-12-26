namespace KungFood.Domain.Models;

/// <summary>What is kept of a household's model key, without the key itself.</summary>
/// <param name="Provider">Whose key it is, or null when what is kept names a provider this version does not know.</param>
/// <param name="HasKey">Whether a key is kept; an OpenAI-compatible service may have none.</param>
/// <param name="NeedsSavingAgain">Whether the kept key does not open, so the household has to save it again.</param>
public sealed record SavedHouseholdModelKey(
    HouseholdModelProvider? Provider,
    string? Region,
    string? Address,
    string? Model,
    bool HasKey,
    DateTimeOffset SavedAt,
    bool NeedsSavingAgain
);
