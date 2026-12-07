namespace KungFood.Domain.Households;

/// <summary>
/// Who is asking, and the household they act in. Only the household handlers make one,
/// after checking the account is a member, so holding one is proof of membership.
/// </summary>
public sealed class Caller
{
    public Caller(Guid accountId, Guid householdId)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(accountId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(householdId, Guid.Empty);
        AccountId = accountId;
        HouseholdId = householdId;
    }

    public Guid AccountId { get; }

    public Guid HouseholdId { get; }
}
