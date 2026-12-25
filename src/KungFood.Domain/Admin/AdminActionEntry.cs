namespace KungFood.Domain.Admin;

/// <summary>One line of the audit log. The emails and the target's name are as they were when it happened.</summary>
/// <param name="AdminName">The acting account's display name now; null when that account no longer exists.</param>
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
