namespace KungFood.Application.PublicCookbooks;

/// <summary>Reads the cookbook a public link opens, for a reader who is not signed in. The token in the address names the household and is the only credential.</summary>
public sealed record ReadPublicCookbook(string? Token);
