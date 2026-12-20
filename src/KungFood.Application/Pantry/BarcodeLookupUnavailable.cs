using FluentResults;

namespace KungFood.Application.Pantry;

public sealed class BarcodeLookupUnavailable() : Error("Open Food Facts could not be reached");
