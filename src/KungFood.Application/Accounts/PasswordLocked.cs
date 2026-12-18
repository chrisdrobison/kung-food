using FluentResults;

namespace KungFood.Application.Accounts;

public sealed class PasswordLocked()
    : Error("password sign-in is locked after too many wrong passwords");
