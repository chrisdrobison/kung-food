using KungFood.Domain.Households;

namespace KungFood.Application.Households;

/// <summary>An owner gives the caller's household a new name. The answer is the household as renamed.</summary>
public sealed record RenameHousehold(Caller Caller, string Name) : IHouseholdScoped;
