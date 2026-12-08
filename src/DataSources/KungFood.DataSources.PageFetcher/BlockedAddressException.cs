namespace KungFood.DataSources.PageFetcher;

/// <summary>Thrown from the connect callback, so the connection is never opened. HTTP wraps it in an <see cref="HttpRequestException"/>.</summary>
internal sealed class BlockedAddressException() : Exception("the address is not public");
