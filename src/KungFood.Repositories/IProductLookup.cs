using KungFood.Domain.Pantry;

namespace KungFood.Repositories;

/// <summary>Asks a public product database what a barcode is. It never throws for a database that cannot be reached.</summary>
public interface IProductLookup
{
    Task<ProductLookupOutcome> FindAsync(
        Barcode barcode,
        CancellationToken cancellationToken = default
    );
}
