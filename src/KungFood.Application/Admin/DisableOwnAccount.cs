using FluentResults;

namespace KungFood.Application.Admin;

public sealed class DisableOwnAccount() : Error("an admin cannot disable their own account");
