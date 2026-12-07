namespace KungFood.Contracts;

/// <summary>The ways the signed-in account can sign in.</summary>
/// <param name="Passkeys">How many passkeys it has.</param>
/// <param name="ExternalLogins">The outside identities linked to it, oldest first.</param>
public sealed record SignInMethods(
    int Passkeys,
    IReadOnlyList<ExternalLoginSummary> ExternalLogins
);
