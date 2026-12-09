using KungFood.Domain.Households;

namespace KungFood.Application.Imports;

/// <summary>Fetches the photo a drafted web page named and keeps a copy of it and a preview, or records why it could not. Sent by the system when the draft is made; running it again, or after the import was saved or discarded, stores nothing.</summary>
public sealed record FetchImportImage(Caller Caller, Guid ImportId) : IHouseholdScoped;
