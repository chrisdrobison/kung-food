namespace KungFood.Domain.CookbookSharing;

/// <summary>A new share with its plain token, which exists only in this value and is handed over once.</summary>
public sealed record IssuedCookbookShare(CookbookShare Share, string Token);
