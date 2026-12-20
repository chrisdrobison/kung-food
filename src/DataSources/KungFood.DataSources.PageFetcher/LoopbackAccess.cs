namespace KungFood.DataSources.PageFetcher;

/// <summary>
/// Lets a test fixture's stand-in sites on loopback be fetched. Not a setting: it is never bound from configuration, so it is not documented or set by a deployer.
/// The tests of this library register it directly; a system the tests start as separate processes sets the two environment variables, which only the Development environment reads.
/// </summary>
internal sealed record LoopbackAccess(bool Allowed = false, string? ClientMetadataOrigin = null)
{
    public const string AllowVariable = "KUNGFOOD_TEST_ALLOW_LOOPBACK";
    public const string ClientMetadataOriginVariable = "KUNGFOOD_TEST_CLIENT_METADATA_ORIGIN";

    public static LoopbackAccess FromEnvironment() =>
        new(
            Environment.GetEnvironmentVariable(AllowVariable) == "true",
            Environment.GetEnvironmentVariable(ClientMetadataOriginVariable)
        );
}
