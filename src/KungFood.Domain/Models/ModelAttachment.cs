namespace KungFood.Domain.Models;

/// <summary>A file sent to a model beside the text: its bytes and media type (<c>application/pdf</c>, <c>image/jpeg</c>, <c>image/png</c>).</summary>
public sealed record ModelAttachment(byte[] Content, string MediaType);
