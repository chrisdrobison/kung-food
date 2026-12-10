using KungFood.Domain.Households;

namespace KungFood.Application.Export;

/// <summary>
/// Reads everything the caller's household keeps of its recipes as the entries of a zip archive, produced one at a time, and hands the archive to <paramref name="Write"/>.
/// The archive is read while the handler runs, so <paramref name="Write"/> must enumerate it before returning; it is not called when the export is refused.
/// </summary>
public sealed record ExportHousehold(
    Caller Caller,
    Func<HouseholdArchive, CancellationToken, Task> Write
) : IHouseholdScoped;
