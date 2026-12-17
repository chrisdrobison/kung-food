namespace KungFood.Domain.CookbookSharing;

/// <summary>What accepting a link did.</summary>
public enum CookbookShareOutcome
{
    /// <summary>The household reads the cookbook now, and the link is used up.</summary>
    Added,

    /// <summary>The household already read the cookbook; the link was not used.</summary>
    AlreadyShared,

    /// <summary>The cookbook is the accepting household's own; the link was not used.</summary>
    YourOwn,
}
