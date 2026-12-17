using KungFood.Domain.Households;

namespace KungFood.Application.Cookbooks;

/// <summary>
/// Asks a model to sort the recipes a cookbook of the caller's household has in no section into its sections or new ones. Nothing is saved.
/// The answer is empty, and no model is asked, when fewer than 2 recipes are in no section.
/// </summary>
public sealed record SuggestCookbookSections(Caller Caller, Guid CookbookId) : IHouseholdScoped;
