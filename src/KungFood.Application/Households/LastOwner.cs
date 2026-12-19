using FluentResults;

namespace KungFood.Application.Households;

public sealed class LastOwner() : Error("the last owner of a household cannot step down");
