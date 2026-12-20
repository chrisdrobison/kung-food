namespace KungFood.Domain.Pantry;

public enum ProductLookupKind
{
    Found,

    /// <summary>The database does not know the barcode, or lookups are switched off.</summary>
    NotFound,

    /// <summary>The database did not answer in time, answered an error, or answered what cannot be read.</summary>
    Unavailable,
}
