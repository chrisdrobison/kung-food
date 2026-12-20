namespace KungFood.Application.Accounts;

/// <summary>Asks whether a sign-up invite token can still be used. Answers <c>Result</c>; refuses with <c>InvitationNotUsable</c> for an unknown, used, expired or revoked token. Says nothing about the bound email. Asked by the sign-up screen before an account or household exists.</summary>
/// <param name="Token">The token from the invite's link.</param>
public sealed record CheckSignUpInvite(string? Token);
