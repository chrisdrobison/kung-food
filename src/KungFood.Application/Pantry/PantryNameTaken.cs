using FluentResults;

namespace KungFood.Application.Pantry;

public sealed class PantryNameTaken() : Error("another location of the household has that name");
