using FluentResults;

namespace KungFood.Application.Pantry;

public sealed class PantryFoodAlreadyStocked()
    : Error("the location already holds stock of that food");
