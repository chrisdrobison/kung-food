using FluentResults;

namespace KungFood.Application.Imports;

public sealed class NoSuchImport() : Error("no import with that id is in the household");
