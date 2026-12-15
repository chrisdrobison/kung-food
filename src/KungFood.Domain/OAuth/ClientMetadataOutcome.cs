namespace KungFood.Domain.OAuth;

/// <summary>The document of a client, or why there is none. <see cref="Problem"/> is set when <see cref="Failure"/> is <see cref="ClientMetadataFailure.DocumentRefused"/>.</summary>
public sealed record ClientMetadataOutcome(
    ClientMetadataDocument? Document,
    ClientMetadataFailure? Failure,
    ClientMetadataProblem? Problem = null
)
{
    public static ClientMetadataOutcome Found(ClientMetadataDocument document) =>
        new(document, null);

    public static ClientMetadataOutcome Failed(
        ClientMetadataFailure failure,
        ClientMetadataProblem? problem = null
    ) => new(null, failure, problem);
}
