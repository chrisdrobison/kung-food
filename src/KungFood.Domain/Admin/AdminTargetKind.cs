namespace KungFood.Domain.Admin;

/// <summary>What kind of thing an admin action was done to.</summary>
public enum AdminTargetKind
{
    Account,
    Server,
    SignUpInvite,
    Household,
}
