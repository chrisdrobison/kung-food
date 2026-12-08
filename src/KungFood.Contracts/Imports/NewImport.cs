namespace KungFood.Contracts;

/// <summary>A web page to import.</summary>
/// <param name="Url">The page's address: an absolute <c>http</c> or <c>https</c> address with no user name or password, up to 2048 characters.</param>
public sealed record NewImport(string? Url);
