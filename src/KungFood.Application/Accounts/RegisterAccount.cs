using KungFood.Domain.Accounts;
using KungFood.Domain.Households;

namespace KungFood.Application.Accounts;

/// <summary>
/// Creates the account a registration named, together with the passkey that was verified for it
/// and the household the account owns.
/// </summary>
[OutsideHousehold("The account exists before any household; registering it starts its first.")]
public sealed record RegisterAccount(Guid Id, string Email, string DisplayName, Passkey Passkey);
