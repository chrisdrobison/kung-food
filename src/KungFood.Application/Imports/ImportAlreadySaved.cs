using FluentResults;

namespace KungFood.Application.Imports;

public sealed class ImportAlreadySaved() : Error("a recipe was already saved from the import");
