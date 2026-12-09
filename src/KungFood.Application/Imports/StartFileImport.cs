using KungFood.Domain.Households;

namespace KungFood.Application.Imports;

/// <summary>Records an import of the uploaded file <paramref name="Content"/> for the caller's household: the file is kept as the import's snapshot and queued for its text to be read. <paramref name="FileName"/> is the name it arrived with.</summary>
public sealed record StartFileImport(Caller Caller, string? FileName, byte[] Content)
    : IHouseholdScoped;
