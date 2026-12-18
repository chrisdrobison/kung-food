namespace KungFood.Domain.Accounts;

/// <summary>What a password may be and when wrong ones lock password sign-in. The core never sees a password; the transport applies the length rule before it hashes.</summary>
public static class PasswordRules
{
    public const int MinLength = 12;
    public const int MaxLength = 128;
    public const int MaxWrongAttempts = 5;
    public static readonly TimeSpan LockDuration = TimeSpan.FromMinutes(15);

    /// <summary>Counted as typed: nothing is trimmed and no characters are required or refused.</summary>
    public static bool IsAcceptable(string password) =>
        password.Length is >= MinLength and <= MaxLength;

    /// <summary>When password sign-in unlocks after this many wrong passwords in a row, or null when it is not locked.</summary>
    public static DateTimeOffset? LockedUntil(int wrongAttempts, DateTimeOffset now) =>
        wrongAttempts >= MaxWrongAttempts ? now + LockDuration : null;

    public static bool IsLocked(DateTimeOffset? lockedUntil, DateTimeOffset now) =>
        lockedUntil > now;
}
