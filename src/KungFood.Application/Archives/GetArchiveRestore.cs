using KungFood.Domain.Households;

namespace KungFood.Application.Archives;

/// <summary>Reads one archive being brought into the caller's household: its state, progress and, once done, its summary.</summary>
public sealed record GetArchiveRestore(Caller Caller, Guid RestoreId) : IHouseholdScoped;
