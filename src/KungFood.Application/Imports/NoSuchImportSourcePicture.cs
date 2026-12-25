using FluentResults;

namespace KungFood.Application.Imports;

public sealed class NoSuchImportSourcePicture() : Error("the import has no such picture");
