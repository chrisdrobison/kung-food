namespace KungFood.Integration.Tests.Invitations;

internal sealed record InvitationBody(Guid Id, string Token, DateTimeOffset ExpiresAt);
