using FluentResults;

namespace KungFood.Application.Recipes;

public sealed class SearchTooLong() : Error("the search is longer than the limit");
