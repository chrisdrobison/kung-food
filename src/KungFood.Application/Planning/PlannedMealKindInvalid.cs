using FluentResults;

namespace KungFood.Application.Planning;

/// <summary>A recipe meal has no recipe, or an eating-out meal has one.</summary>
public sealed class PlannedMealKindInvalid()
    : Error("the kind of meal and its recipe do not go together");
