namespace KungFood.Domain.Accounts;

/// <summary>An account's password as the core keeps it: an opaque hash and the count of wrong passwords since the last right one.</summary>
public sealed record StoredPassword(
    string Hash,
    DateTimeOffset SetAt,
    int WrongAttempts,
    DateTimeOffset? LockedUntil
);
