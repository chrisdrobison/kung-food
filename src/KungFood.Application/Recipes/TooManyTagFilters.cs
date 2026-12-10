using FluentResults;

namespace KungFood.Application.Recipes;

public sealed class TooManyTagFilters() : Error("the list is filtered by more tags than the limit");
