namespace KungFood.Application.Accounts;

/// <summary>Counts a password check the transport made. Fails with <see cref="PasswordLocked"/> when password sign-in is locked, including the attempt that locked it; a right password outside a lock resets the count.</summary>
public sealed record RecordPasswordAttempt(Guid AccountId, bool Correct);
