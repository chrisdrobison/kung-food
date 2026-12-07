using FluentResults;

namespace KungFood.Application.Households;

public sealed class NoSuchHousehold()
    : Error("no household with that id has the account as a member");
