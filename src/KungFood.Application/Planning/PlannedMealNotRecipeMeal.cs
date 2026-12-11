using FluentResults;

namespace KungFood.Application.Planning;

public sealed class PlannedMealNotRecipeMeal()
    : Error("only a recipe meal can be recorded or skipped");
