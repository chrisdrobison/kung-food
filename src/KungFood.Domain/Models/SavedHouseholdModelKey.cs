namespace KungFood.Domain.Models;

/// <summary>What is kept of a household's model key, without the key itself.</summary>
/// <param name="HasKey">Whether a key is kept; an OpenAI-compatible service may have none.</param>
/// <param name="NeedsSavingAgain">Whether the kept key does not open, so the household has to save it again.</param>
public sealed record SavedHouseholdModelKey(
    HouseholdModelProvider Provider,
    string? Region,
    string? Address,
    bool HasKey,
    DateTimeOffset SavedAt,
    bool NeedsSavingAgain
);
