using System.Net.Mail;

namespace KungFood.Domain.Accounts;

public static class AccountRules
{
    public const int DisplayNameMaxLength = 100;

    public static string CleanEmail(string? email) => (email ?? "").Trim().ToLowerInvariant();

    /// <summary>Whether a typed email is the account's, ignoring case and the spaces round it.</summary>
    public static bool IsSameEmail(string? typed, string stored) =>
        string.Equals(typed?.Trim(), stored, StringComparison.OrdinalIgnoreCase);

    public static string CleanDisplayName(string? displayName) => (displayName ?? "").Trim();

    /// <summary>The name an outside provider gave, or the part of the email before the @ when it gave none.</summary>
    public static string ChooseDisplayName(string? providerName, string email)
    {
        var name = CleanDisplayName(providerName);
        if (name.Length == 0)
            name = email[..email.IndexOf('@')];
        return name.Length > DisplayNameMaxLength ? name[..DisplayNameMaxLength] : name;
    }

    public static bool IsEmail(string email) =>
        email.Length is > 0 and <= 254
        && MailAddress.TryCreate(email, out var parsed)
        && parsed.Address == email
        && parsed.Host.Contains('.');
}
