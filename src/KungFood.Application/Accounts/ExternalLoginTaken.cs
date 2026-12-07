using FluentResults;

namespace KungFood.Application.Accounts;

public sealed class ExternalLoginTaken() : Error("the external login belongs to another account");
