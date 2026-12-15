using FluentResults;

namespace KungFood.Application.Pantry;

public sealed class PantryFoodUnknown() : Error("the catalogue has no food with that id");
