namespace KungFood.Domain.Images;

/// <summary>An encoded copy of a picture and the facts of what was written.</summary>
public sealed record ImageVariant(ImageFacts Facts, byte[] Content);
