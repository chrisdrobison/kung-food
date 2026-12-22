using FluentResults;

namespace KungFood.Application.Admin;

public sealed class CannotDisableOwnAccount() : Error("an admin cannot disable their own account");
