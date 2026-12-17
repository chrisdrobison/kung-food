using FluentResults;

namespace KungFood.Application.CookbookSharing;

public sealed class CookbookAlreadyYours() : Error("the cookbook is the household's own");
