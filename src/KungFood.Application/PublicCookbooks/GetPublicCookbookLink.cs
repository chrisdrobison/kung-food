using KungFood.Domain.Households;

namespace KungFood.Application.PublicCookbooks;

/// <summary>Asks for the public link of a cookbook of the caller's household; the answer is null when it is off.</summary>
public sealed record GetPublicCookbookLink(Caller Caller, Guid CookbookId) : IHouseholdScoped;
