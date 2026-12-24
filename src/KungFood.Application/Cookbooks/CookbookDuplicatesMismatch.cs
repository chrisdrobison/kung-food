using FluentResults;

namespace KungFood.Application.Cookbooks;

public sealed class CookbookDuplicatesMismatch()
    : Error("the recipes are not 2 to 50 of the cookbook's, each once");
