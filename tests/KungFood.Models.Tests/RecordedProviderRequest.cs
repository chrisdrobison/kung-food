namespace KungFood.Models.Tests;

/// <summary>One request a provider's client made: where to, every header as one text, and the body.</summary>
internal sealed record RecordedProviderRequest(Uri Address, string Headers, string Body);
