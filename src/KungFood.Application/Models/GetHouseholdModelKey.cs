using KungFood.Domain.Households;

namespace KungFood.Application.Models;

/// <summary>Reads what is kept of the caller's household's model key, never the key.</summary>
public sealed record GetHouseholdModelKey(Caller Caller) : IHouseholdScoped;
