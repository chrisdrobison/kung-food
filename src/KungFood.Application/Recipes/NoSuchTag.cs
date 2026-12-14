using FluentResults;

namespace KungFood.Application.Recipes;

public sealed class NoSuchTag() : Error("no recipe of the household has that tag");
