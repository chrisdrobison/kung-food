using FluentResults;

namespace KungFood.Application.Cookbooks;

public sealed class CookbookTagsMismatch()
    : Error("the tags do not fit the recipes the cookbook has now");
