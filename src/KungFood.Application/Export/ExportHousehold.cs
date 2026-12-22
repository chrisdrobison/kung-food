using KungFood.Domain.Households;

namespace KungFood.Application.Export;

/// <summary>Reads the household's recipe data as the entries of a zip archive, one at a time.</summary>
/// <param name="Write">Receives the archive and must enumerate it before returning; not called when the export is refused.</param>
public sealed record ExportHousehold(
    Caller Caller,
    Func<HouseholdArchive, CancellationToken, Task> Write
) : IHouseholdScoped;
