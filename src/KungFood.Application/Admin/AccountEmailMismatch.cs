using FluentResults;

namespace KungFood.Application.Admin;

public sealed class AccountEmailMismatch() : Error("the email is not the account's email");
