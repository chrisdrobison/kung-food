using KungFood.Domain.Accounts;

namespace KungFood.Domain.Admin;

/// <summary>Whether a new account may become the first instance admin: anyone when no email is set, else only the account with that email.</summary>
public sealed class FirstAdminRule(string? email)
{
    private readonly string _email = AccountRules.CleanEmail(email);

    public bool Allows(string cleanedEmail) =>
        _email.Length == 0
        || string.Equals(_email, cleanedEmail, StringComparison.OrdinalIgnoreCase);
}
