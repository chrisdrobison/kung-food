using FluentResults;

namespace KungFood.Application.Imports;

public sealed class ImportNotSaved() : Error("the import has no saved recipe to undo");
