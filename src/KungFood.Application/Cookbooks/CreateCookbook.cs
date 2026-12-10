using KungFood.Domain.Households;

namespace KungFood.Application.Cookbooks;

/// <summary>Starts an empty cookbook in the caller's household.</summary>
public sealed record CreateCookbook(Caller Caller, string Name, string? Description)
    : IHouseholdScoped;
