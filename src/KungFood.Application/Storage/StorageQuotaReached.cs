using FluentResults;

namespace KungFood.Application.Storage;

/// <summary>An upload or an archive restore was refused because the household is at its storage quota, or the archive is larger than what is left. Nothing was stored.</summary>
public sealed class StorageQuotaReached() : Error("the household is at its storage quota");
