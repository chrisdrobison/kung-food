namespace KungFood.Contracts;

/// <summary>One line of the admin activity log.</summary>
/// <param name="Id">The entry's id.</param>
/// <param name="AdminAccountId">The admin who did it.</param>
/// <param name="AdminEmail">The admin's email as it was then.</param>
/// <param name="AdminName">The admin's display name now; null when that account no longer exists.</param>
/// <param name="Action">What was done.</param>
/// <param name="TargetKind">What kind of thing it was done to.</param>
/// <param name="TargetId">The target's id.</param>
/// <param name="TargetName">The target's name as it was then: an account's email, a sign-up invite's email or "Anyone", a household's name, "Model budget" or "Storage quota" for the server's defaults.</param>
/// <param name="Details">More about the action; null when there is none.</param>
/// <param name="At">When it was done.</param>
public sealed record AdminActionEntry(
    Guid Id,
    Guid AdminAccountId,
    string AdminEmail,
    string? AdminName,
    AdminActionKind Action,
    AdminTargetKind TargetKind,
    Guid TargetId,
    string TargetName,
    string? Details,
    DateTimeOffset At
);
