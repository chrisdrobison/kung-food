using Microsoft.AspNetCore.Identity;

namespace KungFood.Web.Auth;

/// <summary>Hashes and verifies passwords with Identity's hasher. The core only ever sees the hash string.</summary>
public sealed class PasswordSecrets(IPasswordHasher<SessionAccount> hasher)
{
    private static readonly SessionAccount Nobody = new(Guid.Empty, "", "");

    private readonly string _unmatched = hasher.HashPassword(Nobody, Guid.NewGuid().ToString("N"));

    /// <summary>The hash to store for a password.</summary>
    public string Hash(string password) => hasher.HashPassword(Nobody, password);

    /// <summary>Whether the password matches the hash. A hash made with an older iteration count still matches.</summary>
    public bool Matches(string hash, string password) =>
        hasher.VerifyHashedPassword(Nobody, hash, password) != PasswordVerificationResult.Failed;

    /// <summary>The cost of a check for an email with nothing to check against, so it takes as long as one that has.</summary>
    public void MatchNothing(string password) => Matches(_unmatched, password);
}
