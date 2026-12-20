namespace KungFood.Domain.Admin;

/// <summary>What a usable sign-up invite binds the account to.</summary>
/// <param name="Email">The one email that may use it, or null for anyone.</param>
public sealed record UsableSignUpInvite(string? Email)
{
    public bool Allows(string email) => Email is null || Email == email;
}
