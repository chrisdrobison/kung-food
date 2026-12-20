namespace KungFood.Application.Households;

/// <summary>Starts an empty household owned by the account when it belongs to none, as registration does. Answers the account's households either way, as <see cref="ListHouseholds"/> does. Two at once start one.</summary>
public sealed record StartHouseholdIfNone(Guid AccountId);
