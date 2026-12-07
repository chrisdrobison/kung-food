namespace KungFood.Integration.Tests.Google;

internal sealed record IssuedCode(
    GooglePerson Person,
    string ClientId,
    string RedirectUri,
    string Nonce,
    string CodeChallenge
);
