using KungFood.Domain.Accounts;
using Microsoft.AspNetCore.Identity;

namespace KungFood.Web.Auth;

internal static class PasskeyMapping
{
    public static Passkey ToDomain(this UserPasskeyInfo info) =>
        new(
            info.CredentialId,
            info.PublicKey,
            info.SignCount,
            info.CreatedAt,
            info.Transports ?? [],
            info.IsUserVerified,
            info.IsBackupEligible,
            info.IsBackedUp,
            info.AttestationObject,
            info.ClientDataJson,
            info.Aaguid,
            info.Name
        );

    public static UserPasskeyInfo ToIdentity(this Passkey passkey) =>
        new(
            passkey.CredentialId,
            passkey.PublicKey,
            passkey.CreatedAt,
            passkey.SignCount,
            [.. passkey.Transports],
            passkey.IsUserVerified,
            passkey.IsBackupEligible,
            passkey.IsBackedUp,
            passkey.AttestationObject,
            passkey.ClientDataJson
        )
        {
            Name = passkey.Name,
            Aaguid = passkey.Aaguid,
        };

    public static SessionAccount ToSession(this Account account) =>
        new(account.Id, account.Email, account.DisplayName);
}
