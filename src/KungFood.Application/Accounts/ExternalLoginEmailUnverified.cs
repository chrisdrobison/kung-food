using FluentResults;

namespace KungFood.Application.Accounts;

public sealed class ExternalLoginEmailUnverified()
    : Error("the provider does not vouch for the email, so no account is made from it");
