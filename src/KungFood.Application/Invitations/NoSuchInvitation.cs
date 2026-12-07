using FluentResults;

namespace KungFood.Application.Invitations;

public sealed class NoSuchInvitation() : Error("the household has no open invitation with that id");
