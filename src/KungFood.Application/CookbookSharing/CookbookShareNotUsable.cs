using FluentResults;

namespace KungFood.Application.CookbookSharing;

/// <summary>Unknown, expired, used and withdrawn tokens are all this, so a token cannot be probed.</summary>
public sealed class CookbookShareNotUsable() : Error("the cookbook link is not valid");
