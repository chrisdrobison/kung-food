namespace KungFood.Domain.OAuth;

/// <summary>A document accepted, or the problem that refused it.</summary>
public sealed record ClientMetadataVerdict(
    ClientMetadataDocument? Document,
    ClientMetadataProblem? Problem
)
{
    public static ClientMetadataVerdict Accepted(ClientMetadataDocument document) =>
        new(document, null);

    public static ClientMetadataVerdict Refused(ClientMetadataProblem problem) =>
        new(null, problem);
}
