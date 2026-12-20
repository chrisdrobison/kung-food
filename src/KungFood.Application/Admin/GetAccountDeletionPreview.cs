namespace KungFood.Application.Admin;

/// <summary>Names the households that deleting the account would delete too, because it is their only member. Answers <c>Result&lt;AccountDeletionPreview&gt;</c>, or <c>NoSuchAccount</c>. The caller is the person themself or has passed the instance admin policy.</summary>
/// <param name="AccountId">The account that would be deleted.</param>
public sealed record GetAccountDeletionPreview(Guid AccountId);
