using KungFood.Domain.Households;

namespace KungFood.Application.Imports;

/// <summary>Records an import of the page a member's browser sent: <paramref name="Html"/> is kept as the import's snapshot of the page at <paramref name="Url"/> and queued to be drafted, with no fetch.</summary>
public sealed record StartPageImport(Caller Caller, string? Url, byte[] Html) : IHouseholdScoped;
