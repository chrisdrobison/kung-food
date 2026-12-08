using KungFood.Domain.Households;

namespace KungFood.Application.Imports;

/// <summary>Fetches the page of a queued import and keeps its snapshot, or records why it could not. Sent by the system after <see cref="StartImport"/>.</summary>
public sealed record FetchImport(Caller Caller, Guid ImportId) : IHouseholdScoped;
