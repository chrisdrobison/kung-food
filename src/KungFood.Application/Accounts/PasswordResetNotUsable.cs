using FluentResults;

namespace KungFood.Application.Accounts;

public sealed class PasswordResetNotUsable()
    : Error("the reset link is unknown, expired, used or replaced");
