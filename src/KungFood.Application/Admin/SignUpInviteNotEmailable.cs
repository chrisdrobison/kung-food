using FluentResults;

namespace KungFood.Application.Admin;

public sealed class SignUpInviteNotEmailable()
    : Error("a sign-up invite can be emailed only when it is bound to an email");
