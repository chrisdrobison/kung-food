using KungFood.Domain.Households;

namespace KungFood.Application.Imports;

/// <summary>Reads the snapshot of a fetched import and keeps its draft, or records that nothing could be read. Sent by the system after <see cref="FetchImport"/>; running it again replaces the draft with the one the same snapshot gives.</summary>
public sealed record BuildImportDraft(Caller Caller, Guid ImportId) : IHouseholdScoped;
