using FluentResults;

namespace KungFood.Application.Accounts;

public sealed class NoSuchAccount() : Error("no account has that id");
