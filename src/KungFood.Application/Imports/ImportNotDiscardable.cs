using FluentResults;

namespace KungFood.Application.Imports;

public sealed class ImportNotDiscardable()
    : Error("the import is being read, was already discarded or had its recipe deleted");
