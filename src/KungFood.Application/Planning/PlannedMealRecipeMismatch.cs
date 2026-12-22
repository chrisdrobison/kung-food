using FluentResults;

namespace KungFood.Application.Planning;

public sealed class PlannedMealRecipeMismatch() : Error("the planned meal is of another recipe");
