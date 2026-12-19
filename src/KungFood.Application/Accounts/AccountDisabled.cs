using FluentResults;

namespace KungFood.Application.Accounts;

public sealed class AccountDisabled() : Error("an admin has disabled the account");
