using FluentResults;

namespace KungFood.Application.Planning;

/// <summary>The recipe, the meal it is leftovers of and the source scale do not go with the kind of meal.</summary>
public sealed class PlannedMealKindInvalid()
    : Error("the kind of meal and its recipe do not go together");
