namespace KungFood.Contracts;

/// <summary>Asks whether a sign-up invite can still be used.</summary>
/// <param name="Token">The token from the invite's link.</param>
public sealed record SignUpInviteCheck(string? Token);
