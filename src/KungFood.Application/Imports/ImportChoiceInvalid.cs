using FluentResults;

namespace KungFood.Application.Imports;

public sealed class ImportChoiceInvalid()
    : Error("the indexes chosen are none, repeated or not among the recipes found");
