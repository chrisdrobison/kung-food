namespace KungFood.Domain.Cookbooks;

/// <summary>Why two recipes of a cookbook look like the same dish.</summary>
public enum LookalikeReason
{
    /// <summary>Both were saved from one page.</summary>
    SameSource,

    /// <summary>Their titles have the same words, whatever the ingredients.</summary>
    MatchingNames,

    /// <summary>Their titles and their foods overlap a lot.</summary>
    SimilarContent,
}
