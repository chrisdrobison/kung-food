namespace KungFood.Contracts;

/// <summary>A sign-up invite to make.</summary>
/// <param name="Email">The one email that may use it. Leave out for anyone.</param>
/// <param name="SendEmail">Whether to email the link to <c>Email</c>. Needs an email and a server that sends email.</param>
public sealed record NewSignUpInvite(string? Email, bool SendEmail);
