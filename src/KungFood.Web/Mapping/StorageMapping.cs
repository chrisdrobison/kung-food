using KungFood.Application.Storage;
using KungFood.Contracts;

namespace KungFood.Web.Mapping;

internal static class StorageMapping
{
    public static StorageUsedDetail ToDetail(this StorageUsedSummary summary) =>
        new(summary.Bytes, summary.QuotaBytes);
}
