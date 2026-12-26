using KungFood.Domain.Households;
using KungFood.Domain.Models;

namespace KungFood.Application.Models;

/// <summary>Keeps a model key for the caller's household in place of any it had.</summary>
public sealed record SaveHouseholdModelKey(
    Caller Caller,
    HouseholdModelProvider Provider,
    ModelKeySecret? Key,
    string? Region,
    string? Address,
    string? Model
) : IHouseholdScoped;
