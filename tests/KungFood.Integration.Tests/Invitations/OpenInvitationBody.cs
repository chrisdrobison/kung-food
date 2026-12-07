namespace KungFood.Integration.Tests.Invitations;

internal sealed record OpenInvitationBody(
    Guid Id,
    Guid CreatedBy,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt
);
