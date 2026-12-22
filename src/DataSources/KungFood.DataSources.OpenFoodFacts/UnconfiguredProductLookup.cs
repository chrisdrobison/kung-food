using KungFood.Domain.Pantry;
using KungFood.Repositories;

namespace KungFood.DataSources.OpenFoodFacts;

internal sealed class UnconfiguredProductLookup : IProductLookup
{
    public Task<ProductLookupOutcome> FindAsync(
        Barcode barcode,
        CancellationToken cancellationToken = default
    ) => Task.FromResult(ProductLookupOutcome.NotFound);
}
