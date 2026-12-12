using FluentResults;

namespace KungFood.Application.Recipes;

/// <summary>The scale or servings asked for cannot be used. <see cref="Error.Message"/> says why, in words a person can act on.</summary>
public sealed class RecipeScaleInvalid(string reason) : Error(reason);
