using FluentResults;

namespace KungFood.Application.Accounts;

public sealed class NoSuchPasskey() : Error("the account has no passkey with that credential id");
