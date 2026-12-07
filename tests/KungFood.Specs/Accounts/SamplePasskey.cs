using KungFood.Domain.Accounts;

namespace KungFood.Specs.Accounts;

internal static class SamplePasskey
{
    public static Passkey With(byte[] credentialId, uint signCount = 0) =>
        new(
            credentialId,
            [9, 9, 9],
            signCount,
            new DateTimeOffset(2026, 12, 7, 9, 0, 0, TimeSpan.Zero),
            ["internal"],
            IsUserVerified: true,
            IsBackupEligible: true,
            IsBackedUp: false,
            AttestationObject: [4, 5],
            ClientDataJson: [6, 7]
        );
}
