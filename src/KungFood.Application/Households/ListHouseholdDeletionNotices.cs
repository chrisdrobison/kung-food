namespace KungFood.Application.Households;

/// <summary>Lists the notices of households an owner deleted that the account has not dismissed, newest first. Answers <c>Result&lt;IReadOnlyList&lt;HouseholdDeletionNotice&gt;&gt;</c>.</summary>
public sealed record ListHouseholdDeletionNotices(Guid AccountId);
