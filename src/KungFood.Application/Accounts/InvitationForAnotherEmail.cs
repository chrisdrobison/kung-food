using FluentResults;

namespace KungFood.Application.Accounts;

/// <summary>The sign-up invite is bound to a different email than the account being made.</summary>
public sealed class InvitationForAnotherEmail()
    : Error("the invitation is for another email address");
