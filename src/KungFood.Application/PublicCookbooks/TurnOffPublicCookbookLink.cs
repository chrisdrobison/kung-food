using KungFood.Domain.Households;

namespace KungFood.Application.PublicCookbooks;

/// <summary>Turns the public page of a cookbook off and deletes its link. A cookbook that has none is left as it is.</summary>
public sealed record TurnOffPublicCookbookLink(Caller Caller, Guid CookbookId) : IHouseholdScoped;
