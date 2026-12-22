namespace KungFood.Application.Admin;

/// <summary>Makes a sign-up invite, optionally emailing its link, and records it.</summary>
/// <param name="AdminId">The admin making it.</param>
/// <param name="Email">The one email that may use it, as typed; null or blank for anyone.</param>
/// <param name="SendEmail">Whether to email the link to <c>Email</c>.</param>
/// <param name="PageAddress">The address of the register page, without the token. The handler adds <c>#</c> and the token.</param>
public sealed record CreateSignUpInvite(
    Guid AdminId,
    string? Email,
    bool SendEmail,
    string PageAddress
);
