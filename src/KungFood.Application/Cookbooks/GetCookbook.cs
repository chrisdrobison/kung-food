using KungFood.Domain.Households;

namespace KungFood.Application.Cookbooks;

/// <summary>Reads a cookbook of the caller's household with its recipes in the cookbook's order.</summary>
public sealed record GetCookbook(Caller Caller, Guid CookbookId) : IHouseholdScoped;
