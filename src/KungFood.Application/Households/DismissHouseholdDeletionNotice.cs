namespace KungFood.Application.Households;

/// <summary>Removes one of the account's own notices. Answers <c>Result</c>, successful too when there is no such notice or it is another account's, which stays.</summary>
public sealed record DismissHouseholdDeletionNotice(Guid AccountId, Guid NoticeId);
