using FluentResults;

namespace KungFood.Application.Pantry;

public sealed class PantryOrderInvalid()
    : Error("the order does not name each location of the household once");
