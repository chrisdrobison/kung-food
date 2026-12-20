namespace KungFood.Integration.Tests.Pantry;

internal static class ScannedBarcodes
{
    // An EAN-13 with a holding check digit that no other test has used, so each test finds its own requests at the stand-in.
    public static string New()
    {
        var digits =
            "9" + string.Concat(Enumerable.Range(0, 11).Select(_ => Random.Shared.Next(10)));
        var sum = digits.Select((c, i) => (c - '0') * (i % 2 == 0 ? 1 : 3)).Sum();
        return digits + (10 - sum % 10) % 10;
    }
}
