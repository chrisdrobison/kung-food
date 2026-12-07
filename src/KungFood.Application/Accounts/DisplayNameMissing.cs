using FluentResults;

namespace KungFood.Application.Accounts;

public sealed class DisplayNameMissing() : Error("an account was started with no display name");
