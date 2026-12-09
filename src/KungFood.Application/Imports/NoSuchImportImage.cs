using FluentResults;

namespace KungFood.Application.Imports;

public sealed class NoSuchImportImage() : Error("the import has no kept photo");
