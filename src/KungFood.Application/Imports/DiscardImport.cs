using KungFood.Domain.Households;

namespace KungFood.Application.Imports;

/// <summary>Discards an import that is waiting for a choice, waiting for review or failed: its stored snapshot is removed and it leaves the queue.</summary>
public sealed record DiscardImport(Caller Caller, Guid ImportId) : IHouseholdScoped;
