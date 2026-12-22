using KungFood.Domain.Households;

namespace KungFood.Application.Cookbooks;

/// <summary>Reads a cookbook of the caller's household with the current version of every recipe in it, in the cookbook's order, for a print page.</summary>
public sealed record GetPrintableCookbook(Caller Caller, Guid CookbookId) : IHouseholdScoped;
