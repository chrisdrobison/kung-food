using FluentResults;

namespace KungFood.Application.Accounts;

public sealed class NoPassword() : Error("the account has no password");
