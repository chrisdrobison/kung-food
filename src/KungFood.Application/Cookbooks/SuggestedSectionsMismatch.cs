using FluentResults;

namespace KungFood.Application.Cookbooks;

public sealed class SuggestedSectionsMismatch()
    : Error(
        "the sections do not fit the recipes in no section and the sections the cookbook has now"
    );
