namespace KungFood.Domain.Models;

/// <summary>A household's model key as it is read back: what is kept, and the whole usable key, or null when it needs saving again.</summary>
public sealed record StoredHouseholdModelKey(SavedHouseholdModelKey Saved, HouseholdModelKey? Key);
