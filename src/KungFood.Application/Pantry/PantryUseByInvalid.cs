using FluentResults;

namespace KungFood.Application.Pantry;

public sealed class PantryUseByInvalid() : Error("the use-by date is not valid");
