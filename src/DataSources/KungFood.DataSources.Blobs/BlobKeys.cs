using KungFood.Domain.Blobs;

namespace KungFood.DataSources.Blobs;

/// <summary>The one place an object key is composed from a household and a blob id, and read back.</summary>
public static class BlobKeys
{
    public const string Prefix = "households/";

    public static string GetHouseholdPrefix(Guid householdId) => $"{Prefix}{householdId:N}/";

    public static string ComposeKey(Guid householdId, BlobId id) =>
        $"{Prefix}{householdId:N}/blobs/{id.Value:N}";

    public static bool TryParse(string key, out Guid householdId, out BlobId id)
    {
        householdId = default;
        id = default;
        var parts = key.Split('/');
        if (
            parts is not [_, var household, "blobs", var blob]
            || parts[0] != "households"
            || !Guid.TryParseExact(household, "N", out householdId)
            || !Guid.TryParseExact(blob, "N", out var blobGuid)
        )
            return false;

        id = new BlobId(blobGuid);
        return ComposeKey(householdId, id) == key;
    }
}
