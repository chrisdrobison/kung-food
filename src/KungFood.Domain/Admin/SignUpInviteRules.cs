using KungFood.Domain.Mail;
using KungFood.Domain.Text;

namespace KungFood.Domain.Admin;

/// <summary>How long a sign-up invite lasts, how its token is kept, and the email that carries its link.</summary>
public static class SignUpInviteRules
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(14);

    public static IssuedSignUpInvite Issue(
        Guid id,
        string? email,
        Guid createdBy,
        DateTimeOffset now
    ) => new(new SignUpInvite(id, email, createdBy, now, now + Lifetime), UrlSafeToken.New());

    /// <summary>The SHA-256 of the token, which is all that is stored. Null for text that cannot be a token we issued.</summary>
    public static byte[]? HashOf(string? token) => UrlSafeToken.HashOf(token);

    /// <summary>The token goes after a <c>#</c>, so a browser never sends it to a server.</summary>
    public static string LinkTo(string pageAddress, string token) => $"{pageAddress}#{token}";

    public static EmailMessage MailFor(
        string to,
        string adminName,
        string link,
        DateTimeOffset expiresAt
    ) =>
        new(
            to,
            "You're invited to Kung Food",
            $"{adminName} invited you to make an account on Kung Food.\n\n"
                + $"This link works once, until {expiresAt.UtcDateTime.ToString("d MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture)}:\n\n"
                + $"{link}\n"
        );
}
