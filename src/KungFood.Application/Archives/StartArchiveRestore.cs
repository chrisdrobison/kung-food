using KungFood.Domain.Households;

namespace KungFood.Application.Archives;

/// <summary>
/// Keeps the uploaded zip <paramref name="Content"/> and queues it to be brought into the caller's household. The zip is refused, and nothing kept,
/// unless it is a Kung Food archive that passes the guards of <c>ArchiveRules</c>. <paramref name="FileName"/> is the name it arrived with.
/// </summary>
public sealed record StartArchiveRestore(Caller Caller, string? FileName, byte[] Content)
    : IHouseholdScoped;
