using FluentResults;

namespace KungFood.Application.Households;

public sealed class NoSuchMember() : Error("no account with that id is a member of the household");
