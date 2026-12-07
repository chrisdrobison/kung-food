using FluentResults;

namespace KungFood.Application.Accounts;

public sealed class ExternalEmailUnverified()
    : Error("the provider does not vouch for the email, so no account is made from it");
