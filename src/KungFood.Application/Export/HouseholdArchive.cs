namespace KungFood.Application.Export;

/// <summary>
/// A household's archive: the name to download it as and its entries, read as they are enumerated. Enumerate it once, in order,
/// inside the <see cref="ExportHousehold"/> writer it was handed to; the last entry is the manifest, whose counts are those of the entries before it.
/// </summary>
public sealed record HouseholdArchive(string FileName, IAsyncEnumerable<ArchiveEntry> Entries);
