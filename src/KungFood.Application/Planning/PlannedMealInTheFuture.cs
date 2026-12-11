using FluentResults;

namespace KungFood.Application.Planning;

public sealed class PlannedMealInTheFuture() : Error("the planned meal is not yet due");
