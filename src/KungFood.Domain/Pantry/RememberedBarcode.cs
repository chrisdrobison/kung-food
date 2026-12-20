namespace KungFood.Domain.Pantry;

/// <summary>The food a household confirmed for a barcode, which its later scans propose without asking anyone outside.</summary>
public sealed record RememberedBarcode(Barcode Barcode, string FoodId);
