using KungFood.Contracts;

namespace KungFood.Web.Mapping;

internal static class InvitationMapping
{
    public static InvitationSummary ToSummary(this Domain.Invitations.Invitation invitation) =>
        new(invitation.Id, invitation.CreatedBy, invitation.CreatedAt, invitation.ExpiresAt);

    public static InvitationCreated ToCreated(this Domain.Invitations.IssuedInvitation issued) =>
        new(issued.Invitation.Id, issued.Token, issued.Invitation.ExpiresAt);
}
