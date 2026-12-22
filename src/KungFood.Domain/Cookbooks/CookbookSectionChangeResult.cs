namespace KungFood.Domain.Cookbooks;

/// <summary>What came of making or renaming a section.</summary>
public enum CookbookSectionChangeResult
{
    Changed,

    /// <summary>The cookbook, or the section being renamed, is not there.</summary>
    Missing,
    NameTaken,
    Full,

    /// <summary>What was proposed no longer fits: a recipe is gone or in a section now, or a section is gone.</summary>
    Mismatch,
}
