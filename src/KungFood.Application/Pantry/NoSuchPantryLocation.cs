using FluentResults;

namespace KungFood.Application.Pantry;

public sealed class NoSuchPantryLocation()
    : Error("the household's pantry has no location with that id");
