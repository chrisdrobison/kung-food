using FluentResults;

namespace KungFood.Application.Invitations;

public sealed class NotAnOwner()
    : Error("only an owner of the household may manage its invitations");
