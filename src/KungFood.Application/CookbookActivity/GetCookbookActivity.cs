using KungFood.Domain.Households;

namespace KungFood.Application.CookbookActivity;

/// <summary>
/// Reads what happened in a cookbook the household has or reads: the newest entries, each with whether it is new for the caller.
/// A household that reads sees what happened since it accepted the share.
/// </summary>
public sealed record GetCookbookActivity(Caller Caller, Guid CookbookId) : IHouseholdScoped;
