using KungFood.Domain.Households;

namespace KungFood.Application.Recipes;

/// <summary>
/// Gives every recipe of the caller's household that has the tag <paramref name="From"/> the tag <paramref name="To"/> instead, each as a new version.
/// When another tag already has the name <paramref name="To"/> (by <c>TagKey</c>) the two become one, with that tag's spelling.
/// </summary>
public sealed record RenameTag(Caller Caller, string From, string To) : IHouseholdScoped;
