namespace KungFood.SampleData;

/// <summary>Refuses any API but one on this machine, because the sample password is public.</summary>
public static class LocalAddress
{
    public static Uri ReadAddress(string? text) =>
        Uri.TryCreate(text, UriKind.Absolute, out var address)
        && address.Scheme is "http" or "https"
        && address.IsLoopback
            ? address
            : throw new SampleDataException(
                $"\"{text}\" is not an address on this machine. Sample data goes only into an API on localhost: its password is public."
            );
}
