using KungFood.Domain.Households;

namespace KungFood.Application.Models;

/// <summary>Forgets the caller's household's model key.</summary>
public sealed record RemoveHouseholdModelKey(Caller Caller) : IHouseholdScoped;
