using FluentResults;

namespace KungFood.Application.Accounts;

public sealed class ExternalLoginEmailTaken()
    : Error(
        "an account already uses the email of the external login; it must be linked from that account"
    );
