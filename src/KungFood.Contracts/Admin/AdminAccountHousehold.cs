namespace KungFood.Contracts;

/// <summary>A household an account belongs to, as an instance admin sees it.</summary>
/// <param name="Id">The household's id.</param>
/// <param name="Name">The household's name.</param>
/// <param name="Role">The account's role in it.</param>
public sealed record AdminAccountHousehold(Guid Id, string Name, HouseholdRole Role);
