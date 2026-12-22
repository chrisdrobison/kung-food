using KungFood.Domain.Mail;
using KungFood.Domain.Text;

namespace KungFood.Domain.Accounts;

/// <summary>How long a reset link lasts, how often an account may ask for one, and the email that carries it.</summary>
public static class PasswordResetRules
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(30);
    public static readonly int MaxRequests = 3;
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(60);

    public static IssuedPasswordReset Issue(Guid id, Guid accountId, DateTimeOffset now) =>
        new(new PasswordReset(id, accountId, now, now + Lifetime), UrlSafeToken.Generate());

    /// <summary>The SHA-256 of the token, which is all that is stored. Null for text that cannot be a token we issued.</summary>
    public static byte[]? HashToken(string? token) => UrlSafeToken.HashToken(token);

    /// <summary>Builds the reset link, with the token after a <c>#</c>.</summary>
    public static string BuildResetLink(string pageAddress, string token) =>
        $"{pageAddress}#{token}";

    public static EmailMessage BuildResetMail(string to, string link) =>
        new(
            to,
            "Reset your Kung Food password",
            "Someone asked to set a new password for your Kung Food account.\n\n"
                + $"Open this link within {(int)Lifetime.TotalMinutes} minutes to choose one:\n"
                + $"{link}\n\n"
                + "If it was not you, ignore this email. Your password has not changed.\n"
        );
}
