using FluentResults;

namespace KungFood.Application.Pantry;

public sealed class PantryAmountInvalid() : Error("the amount is not valid");
