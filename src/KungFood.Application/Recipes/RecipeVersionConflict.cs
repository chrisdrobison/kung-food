using FluentResults;

namespace KungFood.Application.Recipes;

/// <summary>The recipe was changed by someone else since the version the update started from.</summary>
public sealed class RecipeVersionConflict()
    : Error("the recipe changed since the version it was edited from");
