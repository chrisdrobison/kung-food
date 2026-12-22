using FluentResults;

namespace KungFood.Application.Cookbooks;

public sealed class SuggestedTagsMismatch()
    : Error("the tags do not fit the recipes the cookbook has now");
