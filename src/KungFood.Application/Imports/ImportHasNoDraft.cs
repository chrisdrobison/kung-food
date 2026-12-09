using FluentResults;

namespace KungFood.Application.Imports;

public sealed class ImportHasNoDraft() : Error("the import has no draft to save a recipe from");
