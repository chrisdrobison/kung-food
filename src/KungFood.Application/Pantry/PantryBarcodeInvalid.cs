using FluentResults;

namespace KungFood.Application.Pantry;

public sealed class PantryBarcodeInvalid()
    : Error("a barcode is 8, 12 or 13 digits with a check digit that holds");
