namespace KungFood.Domain.Households;

/// <summary>Marks a message or a port that works before a household exists or across them, and says why.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Interface | AttributeTargets.Method)]
public sealed class OutsideHouseholdAttribute(string reason) : Attribute
{
    public string Reason { get; } = reason;
}
