using FluentResults;

namespace KungFood.Application.Accounts;

public sealed class EmailTaken() : Error("an account already uses that email");
