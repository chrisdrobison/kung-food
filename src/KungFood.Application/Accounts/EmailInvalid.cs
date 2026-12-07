using FluentResults;

namespace KungFood.Application.Accounts;

public sealed class EmailInvalid()
    : Error("an account was started with an email that is not an address");
