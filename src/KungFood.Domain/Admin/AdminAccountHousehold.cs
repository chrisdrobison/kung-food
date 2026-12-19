using KungFood.Domain.Households;

namespace KungFood.Domain.Admin;

/// <summary>A household an account belongs to, as an instance admin sees it: its name and the account's role, nothing inside it.</summary>
public sealed record AdminAccountHousehold(Guid Id, string Name, HouseholdRole Role);
