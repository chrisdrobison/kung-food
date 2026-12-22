namespace KungFood.DataSources.PageFetcher;

/// <summary>Whether tests' loopback stand-in sites may be fetched. Set only by tests, never configuration.</summary>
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
