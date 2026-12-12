using FluentResults;
using KungFood.Domain.Shopping;

namespace KungFood.Application.Shopping;

/// <summary>A batch has no entries or more than <see cref="ShoppingBatch.MaxChanges"/>.</summary>
public sealed class ShoppingBatchSizeInvalid()
    : Error($"a batch holds 1 to {ShoppingBatch.MaxChanges} entries");
