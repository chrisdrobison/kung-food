using KungFood.Domain.Households;

namespace KungFood.Application.Cookbooks;

/// <summary>Deletes a cookbook of the caller's household. Its recipes are kept.</summary>
public sealed record DeleteCookbook(Caller Caller, Guid CookbookId) : IHouseholdScoped;
