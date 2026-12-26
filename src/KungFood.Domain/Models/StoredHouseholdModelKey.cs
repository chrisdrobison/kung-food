namespace KungFood.Domain.Models;

/// <summary>A household's model key as it is read back: what is kept, and the opened key when there is one and it opens.</summary>
public sealed record StoredHouseholdModelKey(SavedHouseholdModelKey Saved, ModelKeySecret? Secret);
