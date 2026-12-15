using FluentResults;

namespace KungFood.Application.Pantry;

public sealed class NoSuchPantryStock() : Error("the household's pantry has no stock with that id");
