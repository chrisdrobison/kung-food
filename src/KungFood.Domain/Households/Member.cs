namespace KungFood.Domain.Households;

/// <summary>A person with a login in a household.</summary>
public sealed record Member(Guid AccountId, string DisplayName, HouseholdRole Role);
