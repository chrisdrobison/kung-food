namespace KungFood.Integration.Tests.Pantry;

internal static class ScannedBarcodes
{
    /// <summary>Creates an unused EAN-13 with a valid check digit.</summary>
    public static string CreateUnused()
    {
        var digits =
            "9" + string.Concat(Enumerable.Range(0, 11).Select(_ => Random.Shared.Next(10)));
        var sum = digits.Select((c, i) => (c - '0') * (i % 2 == 0 ? 1 : 3)).Sum();
        return digits + (10 - sum % 10) % 10;
    }
}
