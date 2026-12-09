using FluentResults;

namespace KungFood.Application.Imports;

public sealed class ImportHasNoChoice()
    : Error("the import is not waiting for a choice of recipes");
