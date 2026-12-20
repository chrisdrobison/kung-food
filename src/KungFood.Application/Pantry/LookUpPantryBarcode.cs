using KungFood.Domain.Households;

namespace KungFood.Application.Pantry;

/// <summary>
/// Proposes the catalogue food for a scanned barcode: the one the household confirmed for it, else the one Open Food Facts's product matches.
/// Reads only: nothing is stored, and Open Food Facts is asked only for a barcode the household has not confirmed.
/// </summary>
public sealed record LookUpPantryBarcode(Caller Caller, string Barcode) : IHouseholdScoped;
