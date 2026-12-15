using FluentResults;

namespace KungFood.Application.Pantry;

public sealed class PantryEntriesInvalid()
    : Error("give 1 to 100 entries, each food at most once per location");
