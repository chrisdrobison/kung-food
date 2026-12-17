namespace KungFood.Contracts;

/// <summary>The public link of a cookbook: where its page is, or nothing when the page is off.</summary>
/// <param name="Path">The page's path on this server, <c>/c/{token}</c>; null when the page is off. Whoever has it can read the cookbook.</param>
/// <param name="CreatedAt">When the link was made; null when the page is off.</param>
public sealed record PublicCookbookLinkStatus(string? Path, DateTimeOffset? CreatedAt);
