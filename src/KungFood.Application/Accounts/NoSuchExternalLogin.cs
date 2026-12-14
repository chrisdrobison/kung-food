using FluentResults;

namespace KungFood.Application.Accounts;

public sealed class NoSuchExternalLogin() : Error("the account has no such external login");
