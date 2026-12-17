using FluentResults;

namespace KungFood.Application.CookbookSharing;

public sealed class CookbookReadOnly()
    : Error("the household may read the cookbook but not change it");
