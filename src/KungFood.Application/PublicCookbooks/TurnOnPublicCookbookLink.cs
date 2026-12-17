using KungFood.Domain.Households;

namespace KungFood.Application.PublicCookbooks;

/// <summary>Turns the public page of a cookbook on, or answers the link it already has.</summary>
public sealed record TurnOnPublicCookbookLink(Caller Caller, Guid CookbookId) : IHouseholdScoped;
