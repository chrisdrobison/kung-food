using KungFood.Domain.Households;

namespace KungFood.Application.Archives;

/// <summary>Adds the recipes, photos and cookbooks of a queued restore's archive to the caller's household, then removes the upload. Sent by the system after <see cref="StartArchiveRestore"/>; running it again after the restore finished does nothing.</summary>
public sealed record RunArchiveRestore(Caller Caller, Guid RestoreId) : IHouseholdScoped;
