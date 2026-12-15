namespace KungFood.Domain.OAuth;

/// <summary>A document accepted, or the problem that refused it.</summary>
public sealed record ClientMetadataReading(
    ClientMetadataDocument? Document,
    ClientMetadataProblem? Problem
)
{
    public static ClientMetadataReading Accepted(ClientMetadataDocument document) =>
        new(document, null);

    public static ClientMetadataReading Refused(ClientMetadataProblem problem) =>
        new(null, problem);
}
