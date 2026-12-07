using FluentResults;

namespace KungFood.Application.Accounts;

public sealed class ExternalLoginIncomplete()
    : Error("the provider named no subject, so there is nothing to key the login on");
