namespace KungFood.DataSources.Postgres.Invitations;

internal static class InvitationMapping
{
    public static Domain.Invitations.Invitation ToDomain(this Invitation row) =>
        new(row.Id, row.HouseholdId, row.CreatedBy, row.CreatedAt, row.ExpiresAt);

    public static Invitation ToRow(
        this Domain.Invitations.Invitation invitation,
        byte[] tokenHash
    ) =>
        new()
        {
            HouseholdId = invitation.HouseholdId,
            Id = invitation.Id,
            TokenHash = tokenHash,
            CreatedBy = invitation.CreatedBy,
            CreatedAt = invitation.CreatedAt,
            ExpiresAt = invitation.ExpiresAt,
        };
}
