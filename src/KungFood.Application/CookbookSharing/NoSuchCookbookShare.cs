using FluentResults;

namespace KungFood.Application.CookbookSharing;

public sealed class NoSuchCookbookShare()
    : Error("the cookbook has no household or link with that id");
