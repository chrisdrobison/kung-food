using KungFood.Domain.Accounts;

namespace KungFood.Application.Accounts;

/// <summary>Keeps the state a passkey is in after a sign-in: its sign count, flags and name.</summary>
public sealed record RecordPasskeyUse(Guid AccountId, Passkey Passkey);
