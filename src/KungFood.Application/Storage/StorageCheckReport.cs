using KungFood.Domain.Storage;

namespace KungFood.Application.Storage;

public sealed record StorageCheckReport(StorageCheck Check, IReadOnlyList<StorageFinding> Findings);
