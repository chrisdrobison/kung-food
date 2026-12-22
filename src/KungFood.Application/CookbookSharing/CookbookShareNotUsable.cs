using FluentResults;

namespace KungFood.Application.CookbookSharing;

/// <summary>Refuses a cookbook link token that is unknown, expired, used or withdrawn.</summary>
public sealed class CookbookShareNotUsable() : Error("the cookbook link is not valid");
