using FluentResults;

namespace KungFood.Application.Planning;

public sealed class PlannedMealAlreadyRecorded()
    : Error("the planned meal already has a cook log entry");
