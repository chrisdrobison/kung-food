using FluentResults;

namespace KungFood.Application.Cookbooks;

public sealed class CookbookSectionNameTaken()
    : Error("another section of the cookbook has that name");
