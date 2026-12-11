using FluentResults;

namespace KungFood.Application.Planning;

public sealed class NoSuchPlannedMeal() : Error("no meal with that id is planned in that week");
