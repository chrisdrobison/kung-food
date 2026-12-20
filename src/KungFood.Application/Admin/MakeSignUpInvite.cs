namespace KungFood.Application.Admin;

/// <summary>An admin makes a sign-up invite and records it. Answers <c>Result&lt;MadeSignUpInvite&gt;</c>; refuses with <c>EmailInvalid</c> for a malformed email and <c>SignUpInviteNotEmailable</c> when the link is to be emailed and there is no email. The caller has already passed the instance admin policy and has checked that mail is configured when <c>SendEmail</c> is set.</summary>
/// <param name="AdminId">The admin making it.</param>
/// <param name="Email">The one email that may use it, as typed; null or blank for anyone.</param>
/// <param name="SendEmail">Whether to email the link to <c>Email</c>.</param>
/// <param name="PageAddress">The address of the register page, without the token. The handler adds <c>#</c> and the token.</param>
public sealed record MakeSignUpInvite(
    Guid AdminId,
    string? Email,
    bool SendEmail,
    string PageAddress
);
