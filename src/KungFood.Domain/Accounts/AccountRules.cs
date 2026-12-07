using System.Net.Mail;

namespace KungFood.Domain.Accounts;

public static class AccountRules
{
    public const int DisplayNameMaxLength = 100;

    public static string CleanEmail(string? email) => (email ?? "").Trim().ToLowerInvariant();

    public static string CleanDisplayName(string? displayName) => (displayName ?? "").Trim();

    public static bool IsEmail(string email) =>
        email.Length is > 0 and <= 254
        && MailAddress.TryCreate(email, out var parsed)
        && parsed.Address == email
        && parsed.Host.Contains('.');
}
