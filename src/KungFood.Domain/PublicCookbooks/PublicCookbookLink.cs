namespace KungFood.Domain.PublicCookbooks;

/// <summary>A cookbook's public link while it is on. <paramref name="Token"/> is the secret in the address itself.</summary>
public sealed record PublicCookbookLink(Guid CookbookId, string Token, DateTimeOffset CreatedAt);
