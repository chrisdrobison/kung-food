namespace KungFood.StandIns;

internal sealed record IssuedCode(
    StandInGoogleAccount Person,
    string ClientId,
    string RedirectUri,
    string Nonce,
    string CodeChallenge
);
