namespace KungFood.Domain.Admin;

/// <summary>One line of the audit log. The emails and the target's name are as they were when it happened.</summary>
public sealed record AdminActionEntry(
    Guid Id,
    Guid AdminAccountId,
    string AdminEmail,
    AdminActionKind Action,
    AdminTargetKind TargetKind,
    Guid TargetId,
    string TargetName,
    string? Details,
    DateTimeOffset At
);
