namespace KungFood.Contracts;

/// <summary>A person with a login in a household.</summary>
/// <param name="AccountId">The member's account id.</param>
/// <param name="DisplayName">What the household calls them.</param>
/// <param name="Role">Their role in this household.</param>
public sealed record HouseholdMember(Guid AccountId, string DisplayName, HouseholdRole Role);
