namespace KungFood.Contracts;

/// <summary>The token of a cookbook link to accept.</summary>
/// <param name="Token">The secret that came with the link, after the <c>#</c>.</param>
public sealed record CookbookShareToken(string? Token);
