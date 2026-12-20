using FluentResults;

namespace KungFood.Application.Admin;

public sealed class NoSuchSignUpInvite() : Error("there is no open sign-up invite with that id");
